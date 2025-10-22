# Financial Price Service

Real-time cryptocurrency price streaming service with REST API and WebSocket support using Kraken.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Internet connection

## Quick Start

### macOS/Linux
```bash
./run.sh
```

### Windows
```powershell
.\run.ps1
```

### Manual
```bash
dotnet restore
dotnet build
dotnet run
```

Service runs on `http://localhost:5000`

## API Endpoints

### REST API

#### List Instruments
```bash
GET http://localhost:5000/api/Quotes/list
```

Response:
```json
[
  {
    "symbol": "BTC/USD",
    "displayName": "Bitcoin / USD",
    "description": "Bitcoin to US Dollar"
  }
]
```

#### Get Price
```bash
GET http://localhost:5000/api/Quotes/{symbol}
```

Example:
```bash
curl http://localhost:5000/api/Quotes/BTC/USD
```

Response:
```json
{
  "symbol": "BTC/USD",
  "price": 108629.50,
  "quantity": 2447.93,
  "timestamp": 1761108558397,
  "updateTime": "2025-10-22T04:49:18.397Z"
}
```

### WebSocket

Endpoint: `ws://localhost:5000/ws`

#### Example
```javascript
const ws = new WebSocket('ws://localhost:5000/ws');

ws.onopen = () => {
    ws.send(JSON.stringify({
        action: "subscribe",
        symbol: "BTC/USD"
    }));
};

ws.onmessage = (event) => {
    const data = JSON.parse(event.data);
    console.log(data);
};
```

#### Subscribe
```json
{
  "action": "subscribe",
  "symbol": "BTC/USD"
}
```

#### Unsubscribe
```json
{
  "action": "unsubscribe",
  "symbol": "BTC/USD"
}
```

#### Price Update
```json
{
  "type": "price_update",
  "data": {
    "symbol": "BTC/USD",
    "price": 108629.50,
    "quantity": 2447.93,
    "timestamp": 1761108558397,
    "updateTime": "2025-10-22T04:49:18.397Z"
  }
}
```

## Testing

- **Swagger UI**: http://localhost:5000
- **cURL**: `curl http://localhost:5000/api/Quotes/list`

## Configuration

Edit `appsettings.json`:

```json
{
  "Instruments": [
    {
      "Symbol": "BTC/USD",
      "DisplayName": "Bitcoin / USD",
      "Description": "Bitcoin to US Dollar"
    }
  ]
}
```

Supported symbols: Any Kraken spot trading pair (BTC/USD, ETH/USD, SOL/USD, etc.)

## Performance

Handles 1,000+ concurrent WebSocket clients:
- Single connection to Kraken for all instruments
- Thread-safe concurrent collections
- Async message broadcasting
- **Works globally - no regional restrictions**

## Project Structure

```
FinancialPriceService/
├── Controllers/QuotesController.cs
├── Models/TradingPair.cs, QuoteData.cs, KrakenTickerMsg.cs
├── Services/IDataStream.cs, KrakenStreamProvider.cs
├── WebSockets/WsHub.cs
├── Program.cs
└── appsettings.json
```

## Troubleshooting

**Port in use:**
```bash
dotnet run --urls "http://localhost:5001"
```

**No price data:**
- Wait 10 seconds after start
- Check internet
- Verify Kraken API access

**WebSocket fails:**
- Service must be running
- Use `ws://` not `wss://`
- Check browser console

## Development

Hot reload:
```bash
dotnet watch run
```

VS Code debug: Press `F5`

## Stack

- .NET 8
- ASP.NET Core
- WebSockets
- Kraken WebSocket API v2
