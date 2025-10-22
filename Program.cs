using FinancialPriceService.Services;
using FinancialPriceService.WebSockets;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Financial Price Service",
        Version = "v1",
        Description = "Live crypto price streaming"
    });
});

builder.Services.AddSingleton<IDataStream, KrakenStreamProvider>();
builder.Services.AddSingleton<WsHub>();
builder.Services.AddHostedService(provider => 
    (KrakenStreamProvider)provider.GetRequiredService<IDataStream>());

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Financial Price Service V1");
    c.RoutePrefix = string.Empty;
});

app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

var wsOpts = new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(120)
};

app.UseWebSockets(wsOpts);

app.Use(async (context, next) =>
{
    if (context.Request.Path == "/ws")
    {
        if (context.WebSockets.IsWebSocketRequest)
        {
            var hub = context.RequestServices.GetRequiredService<WsHub>();
            var ws = await context.WebSockets.AcceptWebSocketAsync();
            
            var log = context.RequestServices.GetRequiredService<ILogger<Program>>();
            log.LogInformation("WS from {IP}", context.Connection.RemoteIpAddress);
            
            await hub.HandleAsync(context, ws);
        }
        else
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("WebSocket required");
        }
    }
    else
    {
        await next();
    }
});

var log = app.Services.GetRequiredService<ILogger<Program>>();
log.LogInformation("==============================================");
log.LogInformation("Financial Price Service");
log.LogInformation("==============================================");
log.LogInformation("API: http://localhost:5000");
log.LogInformation("Docs: http://localhost:5000");
log.LogInformation("WebSocket: ws://localhost:5000/ws");
log.LogInformation("==============================================");

app.Run();
