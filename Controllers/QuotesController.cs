using Microsoft.AspNetCore.Mvc;
using FinancialPriceService.Models;
using FinancialPriceService.Services;

namespace FinancialPriceService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class QuotesController : ControllerBase
{
    private readonly IDataStream _dataStream;
    private readonly ILogger<QuotesController> _logger;

    public QuotesController(
        IDataStream dataStream,
        ILogger<QuotesController> logger)
    {
        _dataStream = dataStream;
        _logger = logger;
    }

    [HttpGet("list")]
    [ProducesResponseType(typeof(IEnumerable<FinancialInstrument>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<FinancialInstrument>> GetList()
    {
        _logger.LogInformation("GET /api/quotes/list");
        
        try
        {
            var instruments = _dataStream.GetAvailableInstruments();
            _logger.LogInformation("Found {Count} instruments", instruments.Count());
            return Ok(instruments);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get instruments");
            return StatusCode(500, new { error = "Unable to fetch instruments" });
        }
    }

    [HttpGet("{*symbol}")]
    [ProducesResponseType(typeof(PriceUpdate), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PriceUpdate> Get(string symbol)
    {
        _logger.LogInformation("GET /api/quotes/{Symbol}", symbol);
        
        try
        {
            var price = _dataStream.GetCurrentPrice(symbol);
            
            if (price == null)
            {
                _logger.LogWarning("Not found: {Symbol}", symbol);
                return NotFound(new { error = $"No data for {symbol}" });
            }

            _logger.LogInformation("{Symbol} = {Price}", symbol, price.Price);
            return Ok(price);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed getting {Symbol}", symbol);
            return StatusCode(500, new { error = "Unable to fetch price" });
        }
    }
}


