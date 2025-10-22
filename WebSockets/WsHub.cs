using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using FinancialPriceService.Models;
using FinancialPriceService.Services;

namespace FinancialPriceService.WebSockets;

// PERFORMANCE: This hub manages 1,000+ WebSocket client connections efficiently by:
// 1. Using ConcurrentDictionary for thread-safe client tracking
// 2. Each client connection runs independently in its own async context
// 3. Non-blocking message send operations to prevent slow clients from affecting others
public class WsHub
{
    private readonly IDataStream _dataStream;
    private readonly ILogger<WsHub> _logger;
    
    // PERFORMANCE: Thread-safe dictionary to track 1,000+ active client connections
    private readonly ConcurrentDictionary<string, WebSocket> _clients;

    public WsHub(
        IDataStream dataStream,
        ILogger<WsHub> logger)
    {
        _dataStream = dataStream;
        _logger = logger;
        _clients = new ConcurrentDictionary<string, WebSocket>();
    }

    public async Task HandleAsync(HttpContext context, WebSocket ws)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        _clients[id] = ws;
        
        _logger.LogInformation("Client {Id} connected. Total: {Count}", id, _clients.Count);

        var subs = new List<string>();
        var callbacks = new Dictionary<string, Action<PriceUpdate>>();

        try
        {
            var buffer = new byte[1024 * 4];
            var sb = new StringBuilder();

            while (ws.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result;
                sb.Clear();

                do
                {
                    result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogInformation("Client {Id} closing", id);
                        
                        await ws.CloseAsync(
                            WebSocketCloseStatus.NormalClosure,
                            "Bye",
                            CancellationToken.None);
                        break;
                    }

                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;

                var msg = sb.ToString();
                _logger.LogDebug("Client {Id}: {Message}", id, msg);

                await HandleRequestAsync(ws, id, msg, subs, callbacks);
            }
        }
        catch (WebSocketException wsEx)
        {
            _logger.LogError(wsEx, "WS error for client {Id}", id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error with client {Id}", id);
        }
        finally
        {
            foreach (var sym in subs)
            {
                if (callbacks.TryGetValue(sym, out var cb))
                {
                    _dataStream.Unsubscribe(sym, cb);
                }
            }

            _clients.TryRemove(id, out _);
            
            _logger.LogInformation("Client {Id} gone. Remaining: {Count}", id, _clients.Count);

            if (ws.State != WebSocketState.Closed)
            {
                try
                {
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Close error for {Id}", id);
                }
            }

            ws.Dispose();
        }
    }

    private async Task HandleRequestAsync(
        WebSocket ws,
        string id,
        string msg,
        List<string> subs,
        Dictionary<string, Action<PriceUpdate>> callbacks)
    {
        try
        {
            var req = JsonSerializer.Deserialize<WsRequest>(msg);
            
            if (req == null)
            {
                await ReplyErrorAsync(ws, "Bad request");
                return;
            }

            switch (req.Action?.ToLowerInvariant())
            {
                case "subscribe":
                    await HandleSubAsync(ws, id, req, subs, callbacks);
                    break;
                    
                case "unsubscribe":
                    await HandleUnsubAsync(ws, req, subs, callbacks);
                    break;
                    
                default:
                    await ReplyErrorAsync(ws, $"Unknown: {req.Action}");
                    break;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Parse error from {Id}", id);
            await ReplyErrorAsync(ws, "Bad JSON");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Request error from {Id}", id);
            await ReplyErrorAsync(ws, "Failed");
        }
    }

    private async Task HandleSubAsync(
        WebSocket ws,
        string id,
        WsRequest req,
        List<string> subs,
        Dictionary<string, Action<PriceUpdate>> callbacks)
    {
        if (string.IsNullOrEmpty(req.Symbol))
        {
            await ReplyErrorAsync(ws, "Need symbol");
            return;
        }

        var sym = req.Symbol.ToUpperInvariant();

        if (subs.Contains(sym))
        {
            await ReplyErrorAsync(ws, $"Already subbed to {sym}");
            return;
        }

        // PERFORMANCE: This callback is invoked when price updates arrive from Kraken
        // Task.Run ensures async execution - critical for handling 1,000+ clients
        // Each client gets updates independently without blocking others
        Action<PriceUpdate> cb = (update) =>
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await PushPriceAsync(ws, update);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Push error to {Id} for {Symbol}", id, sym);
                }
            });
        };

        _dataStream.Subscribe(sym, cb);
        subs.Add(sym);
        callbacks[sym] = cb;

        _logger.LogInformation("Client {Id} subbed to {Symbol}. Total: {Count}", id, sym, subs.Count);

        await ReplyAsync(ws, new
        {
            type = "subscribed",
            symbol = sym,
            message = $"OK: {sym}"
        });
    }

    private async Task HandleUnsubAsync(
        WebSocket ws,
        WsRequest req,
        List<string> subs,
        Dictionary<string, Action<PriceUpdate>> callbacks)
    {
        if (string.IsNullOrEmpty(req.Symbol))
        {
            await ReplyErrorAsync(ws, "Need symbol");
            return;
        }

        var sym = req.Symbol.ToUpperInvariant();

        if (!subs.Contains(sym))
        {
            await ReplyErrorAsync(ws, $"Not subbed to {sym}");
            return;
        }

        if (callbacks.TryGetValue(sym, out var cb))
        {
            _dataStream.Unsubscribe(sym, cb);
            callbacks.Remove(sym);
        }

        subs.Remove(sym);

        _logger.LogInformation("Client unsubbed from {Symbol}", sym);

        await ReplyAsync(ws, new
        {
            type = "unsubscribed",
            symbol = sym,
            message = $"Removed: {sym}"
        });
    }

    private async Task PushPriceAsync(WebSocket ws, PriceUpdate update)
    {
        if (ws.State != WebSocketState.Open)
            return;

        var resp = new
        {
            type = "price_update",
            data = update
        };

        await ReplyAsync(ws, resp);
    }

    private async Task ReplyErrorAsync(WebSocket ws, string err)
    {
        await ReplyAsync(ws, new
        {
            type = "error",
            message = err
        });
    }

    private async Task ReplyAsync(WebSocket ws, object resp)
    {
        if (ws.State != WebSocketState.Open)
            return;

        var json = JsonSerializer.Serialize(resp);
        var bytes = Encoding.UTF8.GetBytes(json);
        var buf = new ArraySegment<byte>(bytes);

        await ws.SendAsync(buf, WebSocketMessageType.Text, true, CancellationToken.None);
    }
}

public class WsRequest
{
    public string Action { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
}

