namespace FinancialPriceService.Models;

public class PriceUpdate
{
    public string Symbol { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }
    public long Timestamp { get; set; }
    public DateTime UpdateTime { get; set; }
}


