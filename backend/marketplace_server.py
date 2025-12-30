from fastapi import FastAPI, APIRouter, HTTPException, Query, Request
from fastapi.middleware.cors import CORSMiddleware
from motor.motor_asyncio import AsyncIOMotorClient
from pydantic import BaseModel, Field
from typing import List, Optional, Dict, Any
from datetime import datetime, timedelta
from dotenv import load_dotenv
from pathlib import Path
import os
import uuid
import random
import asyncio

ROOT_DIR = Path(__file__).parent
load_dotenv(ROOT_DIR / '.env')

# MongoDB connection
mongo_url = os.environ.get('MONGO_URL', 'mongodb://localhost:27017')
client = AsyncIOMotorClient(mongo_url)
db = client[os.environ.get('DB_NAME', 'marketplace')]

# Create the main app
app = FastAPI(title="Digital Commodity Marketplace API")
api_router = APIRouter(prefix="/api")

# ============================================================================
# DATA MODELS
# ============================================================================

class Market(BaseModel):
    """
    Represents a digital commodity market.
    This is NOT a real commodity - it's an expectation-based market share.
    """
    id: str = Field(default_factory=lambda: str(uuid.uuid4()))
    name: str  # e.g., "Digital Cotton Market"
    symbol: str  # e.g., "COTTON"
    description: str
    narrative: str  # The story/theme of this market
    current_price: float  # Current market price in USD/EUR
    price_change_24h: float = 0.0
    price_change_percent_24h: float = 0.0
    total_volume_24h: float = 0.0
    total_market_cap: float = 0.0  # Total value of all units
    total_units_issued: float = 100000.0  # Total market units in circulation
    created_at: datetime = Field(default_factory=datetime.utcnow)
    icon_emoji: str = "📊"  # Visual identifier

class User(BaseModel):
    """User account with fiat balance and market positions"""
    id: str = Field(default_factory=lambda: str(uuid.uuid4()))
    email: str
    name: str
    usd_balance: float = Field(default=10000.0)  # Starting balance
    eur_balance: float = Field(default=0.0)
    positions: Dict[str, float] = Field(default_factory=dict)  # {market_symbol: units_owned}
    created_at: datetime = Field(default_factory=datetime.utcnow)

class Order(BaseModel):
    """Represents a buy or sell order"""
    id: str = Field(default_factory=lambda: str(uuid.uuid4()))
    user_id: str
    market_symbol: str
    order_type: str  # 'buy' or 'sell'
    units: float
    price_per_unit: float
    total_cost: float
    status: str = 'completed'  # 'pending', 'completed', 'cancelled'
    timestamp: datetime = Field(default_factory=datetime.utcnow)

class PricePoint(BaseModel):
    """Historical price point for charting"""
    market_symbol: str
    price: float
    volume: float
    timestamp: datetime = Field(default_factory=datetime.utcnow)

class Portfolio(BaseModel):
    """User's portfolio summary"""
    total_value: float
    cash_balance: float
    positions: List[Dict[str, Any]]
    total_return: float
    total_return_percent: float

# ============================================================================
# MARKET ENGINE - Price Discovery via Buy/Sell Pressure
# ============================================================================

class MarketEngine:
    """
    Core market engine that determines prices based purely on buy/sell pressure.
    No external feeds, no oracles - just supply and demand.
    """

    @staticmethod
    async def execute_trade(user_id: str, market_symbol: str, order_type: str, units: float, current_price: float):
        """
        Execute a trade and update market price based on pressure.
        Buy pressure increases price, sell pressure decreases it.
        """
        # Price impact formula: price changes based on order size relative to market
        market = await db.markets.find_one({"symbol": market_symbol})
        if not market:
            raise HTTPException(status_code=404, detail="Market not found")

        user = await db.users.find_one({"id": user_id})
        if not user:
            raise HTTPException(status_code=404, detail="User not found")

        # Calculate price impact (simplified orderbook simulation)
        # Larger orders create more price movement
        total_issued = market.get('total_units_issued', 100000)
        impact_factor = (units / total_issued) * 100  # Percentage of total supply

        if order_type == 'buy':
            # Buying pressure increases price
            price_impact = 1 + (impact_factor * 0.1)  # 0.1% increase per 1% of supply
            new_price = current_price * price_impact
            total_cost = units * ((current_price + new_price) / 2)  # Average execution price

            # Check if user has enough balance
            if user.get('usd_balance', 0) < total_cost:
                raise HTTPException(status_code=400, detail="Insufficient funds")

            # Update user balance and position
            new_balance = user.get('usd_balance', 0) - total_cost
            positions = user.get('positions', {})
            positions[market_symbol] = positions.get(market_symbol, 0) + units

            await db.users.update_one(
                {"id": user_id},
                {"$set": {"usd_balance": new_balance, "positions": positions}}
            )

        else:  # sell
            # Selling pressure decreases price
            price_impact = 1 - (impact_factor * 0.1)  # 0.1% decrease per 1% of supply
            new_price = current_price * price_impact
            total_proceeds = units * ((current_price + new_price) / 2)  # Average execution price

            # Check if user has enough units
            positions = user.get('positions', {})
            if positions.get(market_symbol, 0) < units:
                raise HTTPException(status_code=400, detail="Insufficient market units")

            # Update user balance and position
            new_balance = user.get('usd_balance', 0) + total_proceeds
            positions[market_symbol] = positions.get(market_symbol, 0) - units

            await db.users.update_one(
                {"id": user_id},
                {"$set": {"usd_balance": new_balance, "positions": positions}}
            )

        # Update market price
        await db.markets.update_one(
            {"symbol": market_symbol},
            {"$set": {"current_price": new_price}}
        )

        # Record the order
        order = Order(
            user_id=user_id,
            market_symbol=market_symbol,
            order_type=order_type,
            units=units,
            price_per_unit=(current_price + new_price) / 2,
            total_cost=total_cost if order_type == 'buy' else total_proceeds
        )
        await db.orders.insert_one(order.dict())

        # Record price point for chart
        price_point = PricePoint(
            market_symbol=market_symbol,
            price=new_price,
            volume=units
        )
        await db.price_history.insert_one(price_point.dict())

        return {
            "success": True,
            "order": order,
            "new_price": new_price,
            "execution_price": (current_price + new_price) / 2
        }

    @staticmethod
    async def initialize_default_markets():
        """Create the initial digital commodity markets"""
        default_markets = [
            {
                "name": "Digital Cotton Market",
                "symbol": "COTTON",
                "description": "Trade expectations on cotton market sentiment",
                "narrative": "Cotton represents global textile demand and agricultural expectations. This market tracks collective sentiment around the cotton economy.",
                "current_price": 50.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "🌱"
            },
            {
                "name": "Digital Fuel Market",
                "symbol": "FUEL",
                "description": "Trade expectations on energy market sentiment",
                "narrative": "Fuel represents energy demand and geopolitical expectations. This market reflects collective views on the energy sector.",
                "current_price": 75.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "⛽"
            },
            {
                "name": "Digital Wheat Market",
                "symbol": "WHEAT",
                "description": "Trade expectations on agricultural market sentiment",
                "narrative": "Wheat represents food security and agricultural expectations. This market captures sentiment around global grain markets.",
                "current_price": 40.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "🌾"
            },
            {
                "name": "Digital Gold Market",
                "symbol": "GOLD",
                "description": "Trade expectations on precious metal sentiment",
                "narrative": "Gold represents value preservation and economic uncertainty expectations. This market tracks sentiment around safe-haven assets.",
                "current_price": 100.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "✨"
            },
            {
                "name": "Digital Steel Market",
                "symbol": "STEEL",
                "description": "Trade expectations on industrial commodity sentiment",
                "narrative": "Steel represents manufacturing demand and infrastructure expectations. This market reflects industrial sector sentiment.",
                "current_price": 60.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "🏗️"
            },
            {
                "name": "Digital Coffee Market",
                "symbol": "COFFEE",
                "description": "Trade expectations on coffee market sentiment",
                "narrative": "Coffee represents consumer demand and agricultural expectations. This market tracks global coffee culture sentiment.",
                "current_price": 30.0,
                "total_units_issued": 100000.0,
                "icon_emoji": "☕"
            }
        ]

        for market_data in default_markets:
            existing = await db.markets.find_one({"symbol": market_data["symbol"]})
            if not existing:
                market = Market(**market_data)
                await db.markets.insert_one(market.dict())
                print(f"Created market: {market.name}")

# ============================================================================
# API ENDPOINTS
# ============================================================================

@api_router.get("/")
async def root():
    return {
        "message": "Welcome to the Digital Commodity Marketplace",
        "description": "Trade expectation-based market shares, not real commodities"
    }

@api_router.get("/markets")
async def get_markets():
    """Get all available digital commodity markets"""
    markets = await db.markets.find().to_list(100)

    # Calculate 24h changes for each market
    for market in markets:
        symbol = market['symbol']

        # Get price from 24h ago
        yesterday = datetime.utcnow() - timedelta(hours=24)
        old_price_doc = await db.price_history.find_one(
            {"market_symbol": symbol, "timestamp": {"$lte": yesterday}},
            sort=[("timestamp", -1)]
        )

        if old_price_doc:
            old_price = old_price_doc['price']
            current_price = market['current_price']
            price_change = current_price - old_price
            price_change_percent = (price_change / old_price) * 100

            market['price_change_24h'] = round(price_change, 2)
            market['price_change_percent_24h'] = round(price_change_percent, 2)

        # Calculate 24h volume
        volume_docs = await db.orders.aggregate([
            {
                "$match": {
                    "market_symbol": symbol,
                    "timestamp": {"$gte": yesterday}
                }
            },
            {
                "$group": {
                    "_id": None,
                    "total_volume": {"$sum": "$total_cost"}
                }
            }
        ]).to_list(1)

        if volume_docs:
            market['total_volume_24h'] = round(volume_docs[0]['total_volume'], 2)

        # Calculate market cap
        market['total_market_cap'] = round(
            market['current_price'] * market['total_units_issued'], 2
        )

        # Remove MongoDB _id
        market.pop('_id', None)

    return {"markets": markets}

@api_router.get("/markets/{symbol}")
async def get_market(symbol: str):
    """Get detailed information about a specific market"""
    market = await db.markets.find_one({"symbol": symbol})
    if not market:
        raise HTTPException(status_code=404, detail="Market not found")

    market.pop('_id', None)
    return {"market": market}

@api_router.get("/markets/{symbol}/chart")
async def get_market_chart(symbol: str, timeframe: str = "24h"):
    """Get price chart data for a market"""

    # Determine timeframe
    if timeframe == "1h":
        start_time = datetime.utcnow() - timedelta(hours=1)
    elif timeframe == "24h":
        start_time = datetime.utcnow() - timedelta(hours=24)
    elif timeframe == "7d":
        start_time = datetime.utcnow() - timedelta(days=7)
    elif timeframe == "30d":
        start_time = datetime.utcnow() - timedelta(days=30)
    else:
        start_time = datetime.utcnow() - timedelta(hours=24)

    # Get price history
    price_points = await db.price_history.find(
        {
            "market_symbol": symbol,
            "timestamp": {"$gte": start_time}
        }
    ).sort("timestamp", 1).to_list(1000)

    # Format for charting
    chart_data = [
        {
            "timestamp": point['timestamp'].isoformat(),
            "price": point['price'],
            "volume": point.get('volume', 0)
        }
        for point in price_points
    ]

    return {"chart_data": chart_data, "timeframe": timeframe}

@api_router.post("/auth/signup")
async def signup(user_data: dict):
    """Create a new user account"""
    try:
        user = User(
            name=user_data.get("name"),
            email=user_data.get("email"),
            usd_balance=10000.0  # Starting balance
        )

        await db.users.insert_one(user.dict())

        user_dict = user.dict()
        user_dict.pop("_id", None)

        return {"success": True, "user": user_dict}
    except Exception as e:
        raise HTTPException(status_code=400, detail=str(e))

@api_router.post("/auth/login")
async def login(credentials: dict):
    """Login user"""
    try:
        email = credentials.get("email")

        user = await db.users.find_one({"email": email})

        if not user:
            # Create demo user if not exists
            user = User(
                name=email.split("@")[0].title(),
                email=email,
                usd_balance=10000.0,
                positions={"COTTON": 10, "GOLD": 5}  # Demo positions
            )
            await db.users.insert_one(user.dict())
            user = user.dict()

        user.pop("_id", None)

        return {"success": True, "user": user}
    except Exception as e:
        raise HTTPException(status_code=400, detail=str(e))

@api_router.post("/trade")
async def execute_trade(trade_data: dict):
    """Execute a buy or sell trade"""
    try:
        user_id = trade_data.get("user_id")
        market_symbol = trade_data.get("market_symbol")
        order_type = trade_data.get("order_type")  # 'buy' or 'sell'
        units = float(trade_data.get("units"))

        # Get current market price
        market = await db.markets.find_one({"symbol": market_symbol})
        if not market:
            raise HTTPException(status_code=404, detail="Market not found")

        current_price = market['current_price']

        # Execute trade through market engine
        result = await MarketEngine.execute_trade(
            user_id=user_id,
            market_symbol=market_symbol,
            order_type=order_type,
            units=units,
            current_price=current_price
        )

        result['order'] = result['order'].dict()

        return result

    except Exception as e:
        raise HTTPException(status_code=400, detail=str(e))

@api_router.get("/users/{user_id}/portfolio")
async def get_portfolio(user_id: str):
    """Get user's portfolio with current values"""
    user = await db.users.find_one({"id": user_id})
    if not user:
        raise HTTPException(status_code=404, detail="User not found")

    positions = user.get('positions', {})
    position_details = []
    total_position_value = 0

    for symbol, units in positions.items():
        if units > 0:
            market = await db.markets.find_one({"symbol": symbol})
            if market:
                current_value = units * market['current_price']
                total_position_value += current_value

                # Calculate P&L (simplified - would need purchase price tracking)
                position_details.append({
                    "symbol": symbol,
                    "name": market['name'],
                    "units": units,
                    "current_price": market['current_price'],
                    "current_value": round(current_value, 2),
                    "icon_emoji": market.get('icon_emoji', '📊')
                })

    cash_balance = user.get('usd_balance', 0)
    total_value = cash_balance + total_position_value

    # Calculate total return (simplified)
    initial_balance = 10000.0
    total_return = total_value - initial_balance
    total_return_percent = (total_return / initial_balance) * 100

    portfolio = {
        "total_value": round(total_value, 2),
        "cash_balance": round(cash_balance, 2),
        "positions_value": round(total_position_value, 2),
        "positions": position_details,
        "total_return": round(total_return, 2),
        "total_return_percent": round(total_return_percent, 2)
    }

    return {"portfolio": portfolio}

@api_router.get("/users/{user_id}/orders")
async def get_user_orders(user_id: str, limit: int = 50):
    """Get user's order history"""
    orders = await db.orders.find(
        {"user_id": user_id}
    ).sort("timestamp", -1).limit(limit).to_list(limit)

    for order in orders:
        order.pop('_id', None)

    return {"orders": orders}

@api_router.post("/users/{user_id}/deposit")
async def deposit_funds(user_id: str, amount: float):
    """Deposit USD into user account"""
    user = await db.users.find_one({"id": user_id})
    if not user:
        raise HTTPException(status_code=404, detail="User not found")

    new_balance = user.get('usd_balance', 0) + amount
    await db.users.update_one(
        {"id": user_id},
        {"$set": {"usd_balance": new_balance}}
    )

    return {"success": True, "new_balance": new_balance}

@api_router.post("/users/{user_id}/withdraw")
async def withdraw_funds(user_id: str, amount: float):
    """Withdraw USD from user account"""
    user = await db.users.find_one({"id": user_id})
    if not user:
        raise HTTPException(status_code=404, detail="User not found")

    current_balance = user.get('usd_balance', 0)
    if current_balance < amount:
        raise HTTPException(status_code=400, detail="Insufficient funds")

    new_balance = current_balance - amount
    await db.users.update_one(
        {"id": user_id},
        {"$set": {"usd_balance": new_balance}}
    )

    return {"success": True, "new_balance": new_balance}

# Include router
app.include_router(api_router)

# CORS middleware
app.add_middleware(
    CORSMiddleware,
    allow_credentials=True,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

# Initialize markets on startup
@app.on_event("startup")
async def startup_event():
    await MarketEngine.initialize_default_markets()
    print("✅ Digital Commodity Marketplace initialized")

@app.on_event("shutdown")
async def shutdown_event():
    client.close()

if __name__ == "__main__":
    import uvicorn
    uvicorn.run(app, host="0.0.0.0", port=8000)
