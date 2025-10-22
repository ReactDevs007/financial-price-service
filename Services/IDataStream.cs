using FinancialPriceService.Models;

namespace FinancialPriceService.Services;

public interface IDataStream
{
    IEnumerable<FinancialInstrument> GetAvailableInstruments();
    PriceUpdate? GetCurrentPrice(string symbol);
    void Subscribe(string symbol, Action<PriceUpdate> callback);
    void Unsubscribe(string symbol, Action<PriceUpdate> callback);
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}


