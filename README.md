# Digital Commodity Marketplace

A consumer-friendly trading platform for expectation-based digital commodity markets.

## Concept

This is **NOT**:
- ❌ A cryptocurrency exchange
- ❌ A traditional commodities broker
- ❌ Connected to real-world commodity prices
- ❌ A prediction market with settlement outcomes

This **IS**:
- ✅ A self-contained digital marketplace
- ✅ Expectation-based trading on commodity narratives
- ✅ Pure supply/demand price discovery (no external feeds)
- ✅ Markets that never expire or resolve

## How It Works

### Price Discovery
Prices are formed **entirely** by user trading activity:
- **Buy pressure** → Price increases
- **Sell pressure** → Price decreases
- Larger orders create more price movement
- No oracles, no external APIs, no real-world price feeds

### Digital Commodity Markets
Each market represents a **narrative** inspired by commodities:

| Market | Symbol | Narrative |
|--------|--------|-----------|
| 🌱 Digital Cotton | COTTON | Global textile demand and agricultural expectations |
| ⛽ Digital Fuel | FUEL | Energy demand and geopolitical expectations |
| 🌾 Digital Wheat | WHEAT | Food security and agricultural expectations |
| ✨ Digital Gold | GOLD | Value preservation and economic uncertainty expectations |
| 🏗️ Digital Steel | STEEL | Manufacturing demand and infrastructure expectations |
| ☕ Digital Coffee | COFFEE | Consumer demand and agricultural expectations |

### User Experience
Designed to feel like **Robinhood** or **Midas**:
- Clean, minimal interface
- Clear buy/sell actions
- No crypto jargon
- Educational messaging
- USD denomination for familiarity

## Features

### For Users
- 💰 **USD Balance**: Deposit/withdraw in familiar currency
- 📊 **Live Charts**: Real-time price charts from actual trades
- 🎯 **Simple Trading**: Clear buy/sell interface
- 💼 **Portfolio**: Track positions and performance
- 📈 **Market Activity**: Volume and price change indicators

### Technical Architecture
- **Backend**: FastAPI + MongoDB
- **Frontend**: React + Tailwind CSS
- **Market Engine**: Custom order matching with price impact calculation
- **Price History**: Continuous recording for charting
- **Real-time Updates**: Automatic data refresh

## Quick Start

### Prerequisites
- Python 3.9+
- Node.js 16+
- MongoDB (local or cloud)

### Backend Setup

```bash
cd backend

# Create virtual environment
python -m venv venv
source venv/bin/activate  # On Windows: venv\Scripts\activate

# Install dependencies
pip install -r requirements.txt

# Configure environment
cp .env.example .env
# Edit .env with your MongoDB connection string

# Run server
python marketplace_server.py
```

Server runs at: `http://localhost:8000`
API docs at: `http://localhost:8000/docs`

### Frontend Setup

```bash
cd frontend

# Install dependencies
npm install

# Configure environment
cp .env.example .env
# Default API URL: http://localhost:8000/api

# Run development server
npm start
```

App runs at: `http://localhost:3000`

## API Endpoints

### Markets
- `GET /api/markets` - List all digital commodity markets
- `GET /api/markets/{symbol}` - Get market details
- `GET /api/markets/{symbol}/chart` - Get price chart data

### Trading
- `POST /api/trade` - Execute buy/sell order
```json
{
  "user_id": "user-uuid",
  "market_symbol": "COTTON",
  "order_type": "buy",
  "units": 10.5
}
```

### Portfolio
- `GET /api/users/{user_id}/portfolio` - Get user portfolio
- `GET /api/users/{user_id}/orders` - Get order history
- `POST /api/users/{user_id}/deposit` - Deposit funds
- `POST /api/users/{user_id}/withdraw` - Withdraw funds

### Authentication
- `POST /api/auth/signup` - Create account
- `POST /api/auth/login` - Login

## Market Engine

### Price Impact Formula

```python
# Percentage of total market supply being traded
impact_factor = (units / total_units_issued) * 100

# Buy pressure increases price
if order_type == 'buy':
    price_impact = 1 + (impact_factor * 0.1)
    new_price = current_price * price_impact

# Sell pressure decreases price
else:
    price_impact = 1 - (impact_factor * 0.1)
    new_price = current_price * price_impact
```

### Average Execution Price
Orders execute at the average between starting and ending price to simulate slippage:

```python
execution_price = (current_price + new_price) / 2
total_cost = units * execution_price
```

## Design Principles

### 1. **Transparency**
Users clearly understand:
- These are NOT real commodities
- Prices are formed by user activity only
- No external settlement or outcomes

### 2. **Simplicity**
- Minimal jargon
- Clear buy/sell actions
- Familiar USD denomination
- Clean, modern interface

### 3. **Trust**
- Educational messaging
- Visible market activity
- Clear position tracking
- Straightforward mechanics

### 4. **Engagement**
- Living markets that never expire
- Continuous price discovery
- Portfolio tracking
- Order history

## Educational Messaging

Throughout the app, users see clear explanations:

> "These are digital market shares driven by collective sentiment, not real commodity prices. Prices are formed entirely by user trading activity within this app."

> "Prices adjust based on buy/sell pressure. Larger orders create more price movement."

## Data Models

### Market
```python
{
  "id": "uuid",
  "name": "Digital Cotton Market",
  "symbol": "COTTON",
  "narrative": "Cotton represents global textile demand...",
  "current_price": 50.0,
  "total_units_issued": 100000.0,
  "icon_emoji": "🌱"
}
```

### User Position
```python
{
  "user_id": "uuid",
  "usd_balance": 10000.0,
  "positions": {
    "COTTON": 15.5,
    "GOLD": 8.2
  }
}
```

### Order
```python
{
  "id": "uuid",
  "user_id": "uuid",
  "market_symbol": "COTTON",
  "order_type": "buy",
  "units": 10.0,
  "price_per_unit": 50.25,
  "total_cost": 502.50,
  "timestamp": "2025-01-15T10:30:00Z"
}
```

## Future Enhancements

Potential features to consider:
- [ ] Market depth visualization (order book view)
- [ ] Social sentiment indicators
- [ ] Market maker bot for initial liquidity
- [ ] Advanced charting (candlesticks, indicators)
- [ ] Limit orders (not just market orders)
- [ ] Mobile app version
- [ ] Push notifications for price movements
- [ ] Leaderboard/social features
- [ ] More digital commodity markets

## Legal & Compliance

**Important Notes:**
- This is a demonstration/prototype application
- Not intended for real financial transactions
- Consult legal counsel before public deployment
- May require financial services licensing depending on jurisdiction
- Educational and entertainment purposes only

## License

MIT License - See LICENSE file for details

## Contributing

This is a prototype/design concept. Contributions welcome for:
- UI/UX improvements
- Additional market types
- Enhanced charting
- Better price discovery algorithms
- Performance optimizations

---

**Built with:**
- FastAPI
- React
- MongoDB
- Tailwind CSS

**Inspired by:**
- Robinhood's clean trading interface
- Midas's modern financial UX
- Prediction markets (but simplified)
- Sentiment-based trading concepts
