import React, { useState, useEffect } from 'react';
import { BrowserRouter as Router, Routes, Route, Link, useNavigate, useParams } from 'react-router-dom';
import './App.css';

const API_URL = process.env.REACT_APP_API_URL || 'http://localhost:8000/api';

// ============================================================================
// UTILITY COMPONENTS
// ============================================================================

const Logo = () => (
  <div className="text-2xl font-bold bg-gradient-to-r from-blue-600 to-purple-600 bg-clip-text text-transparent">
    Marketplace
  </div>
);

const InfoBanner = () => (
  <div className="bg-blue-50 border border-blue-200 rounded-lg p-4 mb-6">
    <div className="flex items-start gap-3">
      <div className="text-2xl">ℹ️</div>
      <div>
        <h3 className="font-semibold text-gray-900 mb-1">Expectation-Based Markets</h3>
        <p className="text-sm text-gray-600">
          These are digital market shares driven by collective sentiment, not real commodity prices.
          Prices are formed entirely by user trading activity within this app.
        </p>
      </div>
    </div>
  </div>
);

// ============================================================================
// NAVIGATION
// ============================================================================

const Navigation = ({ currentUser }) => {
  const navigate = useNavigate();

  return (
    <nav className="bg-white border-b border-gray-200 sticky top-0 z-50">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="flex justify-between items-center h-16">
          <div className="flex items-center gap-8">
            <Link to="/" className="flex items-center">
              <Logo />
            </Link>
            <div className="hidden md:flex gap-6">
              <Link to="/" className="text-gray-700 hover:text-gray-900 font-medium">
                Markets
              </Link>
              <Link to="/portfolio" className="text-gray-700 hover:text-gray-900 font-medium">
                Portfolio
              </Link>
            </div>
          </div>

          <div className="flex items-center gap-4">
            {currentUser && (
              <div className="text-right">
                <div className="text-sm text-gray-500">Cash Balance</div>
                <div className="text-lg font-bold text-gray-900">
                  ${currentUser.usd_balance?.toFixed(2) || '0.00'}
                </div>
              </div>
            )}
            <button
              onClick={() => navigate('/portfolio')}
              className="bg-blue-600 text-white px-4 py-2 rounded-lg font-medium hover:bg-blue-700 transition"
            >
              {currentUser ? currentUser.name : 'Login'}
            </button>
          </div>
        </div>
      </div>
    </nav>
  );
};

// ============================================================================
// HOME PAGE - Market List
// ============================================================================

const MarketCard = ({ market }) => {
  const navigate = useNavigate();
  const isPositive = market.price_change_24h >= 0;

  return (
    <div
      onClick={() => navigate(`/market/${market.symbol}`)}
      className="bg-white rounded-xl border border-gray-200 p-6 hover:shadow-lg transition cursor-pointer"
    >
      <div className="flex items-start justify-between mb-4">
        <div className="flex items-center gap-3">
          <div className="text-4xl">{market.icon_emoji}</div>
          <div>
            <h3 className="text-xl font-bold text-gray-900">{market.symbol}</h3>
            <p className="text-sm text-gray-500">{market.name}</p>
          </div>
        </div>
      </div>

      <div className="space-y-3">
        <div>
          <div className="text-3xl font-bold text-gray-900">
            ${market.current_price.toFixed(2)}
          </div>
          <div className="text-sm text-gray-500">per unit</div>
        </div>

        {market.price_change_24h !== undefined && (
          <div className={`text-sm font-semibold ${isPositive ? 'text-green-600' : 'text-red-600'}`}>
            {isPositive ? '▲' : '▼'} ${Math.abs(market.price_change_24h).toFixed(2)} (
            {isPositive ? '+' : ''}{market.price_change_percent_24h?.toFixed(2)}%) 24h
          </div>
        )}

        <div className="pt-3 border-t border-gray-100 grid grid-cols-2 gap-4 text-sm">
          <div>
            <div className="text-gray-500">Market Cap</div>
            <div className="font-semibold text-gray-900">
              ${(market.total_market_cap / 1000000).toFixed(2)}M
            </div>
          </div>
          <div>
            <div className="text-gray-500">24h Volume</div>
            <div className="font-semibold text-gray-900">
              ${(market.total_volume_24h / 1000).toFixed(1)}K
            </div>
          </div>
        </div>
      </div>

      <div className="mt-4 pt-4 border-t border-gray-100">
        <p className="text-xs text-gray-600 line-clamp-2">{market.narrative}</p>
      </div>
    </div>
  );
};

const HomePage = ({ markets, loading }) => {
  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
      <div className="mb-8">
        <h1 className="text-4xl font-bold text-gray-900 mb-2">Digital Commodity Markets</h1>
        <p className="text-lg text-gray-600">
          Trade expectation-based market shares driven by sentiment and activity
        </p>
      </div>

      <InfoBanner />

      {loading ? (
        <div className="text-center py-12">
          <div className="text-gray-500">Loading markets...</div>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
          {markets.map((market) => (
            <MarketCard key={market.symbol} market={market} />
          ))}
        </div>
      )}
    </div>
  );
};

// ============================================================================
// MARKET DETAIL PAGE
// ============================================================================

const SimpleChart = ({ chartData, timeframe }) => {
  if (!chartData || chartData.length === 0) {
    return (
      <div className="bg-gray-50 rounded-lg p-8 text-center text-gray-500">
        No chart data available yet. Start trading to see price movement!
      </div>
    );
  }

  // Find min and max prices for scaling
  const prices = chartData.map(d => d.price);
  const minPrice = Math.min(...prices);
  const maxPrice = Math.max(...prices);
  const priceRange = maxPrice - minPrice || 1;

  // Create simple SVG line chart
  const width = 100; // percentage
  const height = 200; // pixels
  const padding = 20;

  const points = chartData.map((point, index) => {
    const x = (index / (chartData.length - 1)) * (width - 2 * padding) + padding;
    const y = height - ((point.price - minPrice) / priceRange) * (height - 2 * padding) - padding;
    return `${x},${y}`;
  }).join(' ');

  const isPositive = chartData[chartData.length - 1].price >= chartData[0].price;

  return (
    <div className="bg-white rounded-lg border border-gray-200 p-6">
      <div className="mb-4">
        <div className="text-2xl font-bold text-gray-900">
          ${chartData[chartData.length - 1].price.toFixed(2)}
        </div>
        <div className={`text-sm ${isPositive ? 'text-green-600' : 'text-red-600'}`}>
          {isPositive ? '▲' : '▼'} {timeframe} trend
        </div>
      </div>

      <svg viewBox={`0 0 ${width} ${height}`} className="w-full" style={{ height: '250px' }}>
        {/* Grid lines */}
        <line x1={padding} y1={padding} x2={padding} y2={height - padding} stroke="#e5e7eb" strokeWidth="1" />
        <line x1={padding} y1={height - padding} x2={width - padding} y2={height - padding} stroke="#e5e7eb" strokeWidth="1" />

        {/* Price line */}
        <polyline
          points={points}
          fill="none"
          stroke={isPositive ? '#10b981' : '#ef4444'}
          strokeWidth="2"
        />

        {/* Data points */}
        {chartData.map((point, index) => {
          const x = (index / (chartData.length - 1)) * (width - 2 * padding) + padding;
          const y = height - ((point.price - minPrice) / priceRange) * (height - 2 * padding) - padding;
          return (
            <circle
              key={index}
              cx={x}
              cy={y}
              r="3"
              fill={isPositive ? '#10b981' : '#ef4444'}
            />
          );
        })}
      </svg>

      <div className="mt-4 flex justify-between text-xs text-gray-500">
        <span>{new Date(chartData[0].timestamp).toLocaleString()}</span>
        <span>{new Date(chartData[chartData.length - 1].timestamp).toLocaleString()}</span>
      </div>
    </div>
  );
};

const TradePanel = ({ market, currentUser, onTradeComplete }) => {
  const [orderType, setOrderType] = useState('buy');
  const [units, setUnits] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  const estimatedCost = units ? (parseFloat(units) * market.current_price).toFixed(2) : '0.00';

  const handleTrade = async () => {
    if (!units || parseFloat(units) <= 0) {
      setError('Please enter a valid quantity');
      return;
    }

    setLoading(true);
    setError('');

    try {
      const response = await fetch(`${API_URL}/trade`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          user_id: currentUser.id,
          market_symbol: market.symbol,
          order_type: orderType,
          units: parseFloat(units)
        })
      });

      const data = await response.json();

      if (data.success) {
        setUnits('');
        if (onTradeComplete) onTradeComplete();
      } else {
        setError(data.detail || 'Trade failed');
      }
    } catch (err) {
      setError('Network error. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="bg-white rounded-xl border border-gray-200 p-6">
      <h3 className="text-xl font-bold text-gray-900 mb-6">Trade {market.symbol}</h3>

      {/* Buy/Sell Toggle */}
      <div className="flex gap-2 mb-6">
        <button
          onClick={() => setOrderType('buy')}
          className={`flex-1 py-3 rounded-lg font-semibold transition ${
            orderType === 'buy'
              ? 'bg-green-600 text-white'
              : 'bg-gray-100 text-gray-700 hover:bg-gray-200'
          }`}
        >
          Buy
        </button>
        <button
          onClick={() => setOrderType('sell')}
          className={`flex-1 py-3 rounded-lg font-semibold transition ${
            orderType === 'sell'
              ? 'bg-red-600 text-white'
              : 'bg-gray-100 text-gray-700 hover:bg-gray-200'
          }`}
        >
          Sell
        </button>
      </div>

      {/* Units Input */}
      <div className="mb-4">
        <label className="block text-sm font-medium text-gray-700 mb-2">
          Units
        </label>
        <input
          type="number"
          value={units}
          onChange={(e) => setUnits(e.target.value)}
          placeholder="0.00"
          className="w-full px-4 py-3 border border-gray-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500"
          step="0.01"
          min="0"
        />
      </div>

      {/* Estimated Cost */}
      <div className="bg-gray-50 rounded-lg p-4 mb-6">
        <div className="flex justify-between items-center mb-2">
          <span className="text-sm text-gray-600">Price per unit</span>
          <span className="font-semibold text-gray-900">${market.current_price.toFixed(2)}</span>
        </div>
        <div className="flex justify-between items-center pt-2 border-t border-gray-200">
          <span className="text-sm font-medium text-gray-900">Estimated {orderType === 'buy' ? 'Cost' : 'Proceeds'}</span>
          <span className="text-xl font-bold text-gray-900">${estimatedCost}</span>
        </div>
      </div>

      {/* Error Message */}
      {error && (
        <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg mb-4 text-sm">
          {error}
        </div>
      )}

      {/* Trade Button */}
      <button
        onClick={handleTrade}
        disabled={loading || !units}
        className={`w-full py-4 rounded-lg font-bold text-white transition ${
          orderType === 'buy'
            ? 'bg-green-600 hover:bg-green-700'
            : 'bg-red-600 hover:bg-red-700'
        } disabled:opacity-50 disabled:cursor-not-allowed`}
      >
        {loading ? 'Processing...' : `${orderType === 'buy' ? 'Buy' : 'Sell'} ${market.symbol}`}
      </button>

      {/* Info */}
      <p className="mt-4 text-xs text-gray-500 text-center">
        Prices adjust based on buy/sell pressure. Larger orders create more price movement.
      </p>
    </div>
  );
};

const MarketDetailPage = ({ currentUser, onUserUpdate }) => {
  const { symbol } = useParams();
  const [market, setMarket] = useState(null);
  const [chartData, setChartData] = useState([]);
  const [timeframe, setTimeframe] = useState('24h');
  const [loading, setLoading] = useState(true);

  const fetchMarketData = async () => {
    try {
      const [marketRes, chartRes] = await Promise.all([
        fetch(`${API_URL}/markets/${symbol}`),
        fetch(`${API_URL}/markets/${symbol}/chart?timeframe=${timeframe}`)
      ]);

      const marketData = await marketRes.json();
      const chartDataRes = await chartRes.json();

      setMarket(marketData.market);
      setChartData(chartDataRes.chart_data);
    } catch (error) {
      console.error('Error fetching market data:', error);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchMarketData();
    const interval = setInterval(fetchMarketData, 10000); // Refresh every 10s
    return () => clearInterval(interval);
  }, [symbol, timeframe]);

  const handleTradeComplete = async () => {
    // Refresh market data and user data
    await fetchMarketData();
    if (onUserUpdate) onUserUpdate();
  };

  if (loading || !market) {
    return (
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <div className="text-center">Loading...</div>
      </div>
    );
  }

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
      {/* Header */}
      <div className="mb-8">
        <div className="flex items-center gap-4 mb-4">
          <div className="text-5xl">{market.icon_emoji}</div>
          <div>
            <h1 className="text-4xl font-bold text-gray-900">{market.name}</h1>
            <p className="text-lg text-gray-600">{market.symbol}</p>
          </div>
        </div>
        <p className="text-gray-700">{market.description}</p>
      </div>

      {/* Narrative */}
      <div className="bg-blue-50 border border-blue-200 rounded-lg p-6 mb-8">
        <h3 className="font-semibold text-gray-900 mb-2">Market Narrative</h3>
        <p className="text-gray-700">{market.narrative}</p>
      </div>

      {/* Main Content */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-8">
        {/* Chart */}
        <div className="lg:col-span-2">
          <SimpleChart chartData={chartData} timeframe={timeframe} />

          {/* Timeframe Selector */}
          <div className="flex gap-2 mt-4">
            {['1h', '24h', '7d', '30d'].map((tf) => (
              <button
                key={tf}
                onClick={() => setTimeframe(tf)}
                className={`px-4 py-2 rounded-lg font-medium transition ${
                  timeframe === tf
                    ? 'bg-blue-600 text-white'
                    : 'bg-gray-100 text-gray-700 hover:bg-gray-200'
                }`}
              >
                {tf}
              </button>
            ))}
          </div>
        </div>

        {/* Trade Panel */}
        <div>
          {currentUser ? (
            <TradePanel
              market={market}
              currentUser={currentUser}
              onTradeComplete={handleTradeComplete}
            />
          ) : (
            <div className="bg-white rounded-xl border border-gray-200 p-6 text-center">
              <p className="text-gray-600 mb-4">Login to start trading</p>
              <button className="bg-blue-600 text-white px-6 py-3 rounded-lg font-semibold hover:bg-blue-700">
                Login
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};

// ============================================================================
// PORTFOLIO PAGE
// ============================================================================

const PortfolioPage = ({ currentUser, onUserUpdate }) => {
  const [portfolio, setPortfolio] = useState(null);
  const [orders, setOrders] = useState([]);
  const [loading, setLoading] = useState(true);

  const fetchPortfolioData = async () => {
    if (!currentUser) return;

    try {
      const [portfolioRes, ordersRes] = await Promise.all([
        fetch(`${API_URL}/users/${currentUser.id}/portfolio`),
        fetch(`${API_URL}/users/${currentUser.id}/orders?limit=10`)
      ]);

      const portfolioData = await portfolioRes.json();
      const ordersData = await ordersRes.json();

      setPortfolio(portfolioData.portfolio);
      setOrders(ordersData.orders);
    } catch (error) {
      console.error('Error fetching portfolio:', error);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchPortfolioData();
    const interval = setInterval(fetchPortfolioData, 15000); // Refresh every 15s
    return () => clearInterval(interval);
  }, [currentUser]);

  if (!currentUser) {
    return (
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <div className="bg-white rounded-xl border border-gray-200 p-12 text-center">
          <h2 className="text-2xl font-bold text-gray-900 mb-4">Login Required</h2>
          <p className="text-gray-600 mb-6">Please log in to view your portfolio</p>
          <button className="bg-blue-600 text-white px-6 py-3 rounded-lg font-semibold hover:bg-blue-700">
            Login
          </button>
        </div>
      </div>
    );
  }

  if (loading || !portfolio) {
    return (
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <div className="text-center">Loading portfolio...</div>
      </div>
    );
  }

  const isPositiveReturn = portfolio.total_return >= 0;

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
      {/* Header */}
      <div className="mb-8">
        <h1 className="text-4xl font-bold text-gray-900 mb-2">Portfolio</h1>
        <p className="text-lg text-gray-600">Your digital commodity holdings</p>
      </div>

      {/* Portfolio Summary */}
      <div className="grid grid-cols-1 md:grid-cols-4 gap-6 mb-8">
        <div className="bg-white rounded-xl border border-gray-200 p-6">
          <div className="text-sm text-gray-500 mb-1">Total Value</div>
          <div className="text-3xl font-bold text-gray-900">
            ${portfolio.total_value.toFixed(2)}
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6">
          <div className="text-sm text-gray-500 mb-1">Cash Balance</div>
          <div className="text-3xl font-bold text-gray-900">
            ${portfolio.cash_balance.toFixed(2)}
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6">
          <div className="text-sm text-gray-500 mb-1">Positions Value</div>
          <div className="text-3xl font-bold text-gray-900">
            ${portfolio.positions_value.toFixed(2)}
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6">
          <div className="text-sm text-gray-500 mb-1">Total Return</div>
          <div className={`text-3xl font-bold ${isPositiveReturn ? 'text-green-600' : 'text-red-600'}`}>
            {isPositiveReturn ? '+' : ''}${portfolio.total_return.toFixed(2)}
          </div>
          <div className={`text-sm ${isPositiveReturn ? 'text-green-600' : 'text-red-600'}`}>
            {isPositiveReturn ? '+' : ''}{portfolio.total_return_percent.toFixed(2)}%
          </div>
        </div>
      </div>

      {/* Positions */}
      <div className="bg-white rounded-xl border border-gray-200 p-6 mb-8">
        <h2 className="text-2xl font-bold text-gray-900 mb-6">Your Positions</h2>

        {portfolio.positions.length === 0 ? (
          <div className="text-center py-12 text-gray-500">
            <div className="text-4xl mb-4">📊</div>
            <p>No positions yet. Start trading to build your portfolio!</p>
          </div>
        ) : (
          <div className="space-y-4">
            {portfolio.positions.map((position) => (
              <div key={position.symbol} className="flex items-center justify-between p-4 bg-gray-50 rounded-lg">
                <div className="flex items-center gap-4">
                  <div className="text-3xl">{position.icon_emoji}</div>
                  <div>
                    <div className="font-bold text-gray-900">{position.symbol}</div>
                    <div className="text-sm text-gray-500">{position.name}</div>
                  </div>
                </div>

                <div className="text-right">
                  <div className="font-bold text-gray-900">{position.units.toFixed(2)} units</div>
                  <div className="text-sm text-gray-500">@ ${position.current_price.toFixed(2)}</div>
                </div>

                <div className="text-right">
                  <div className="text-xl font-bold text-gray-900">${position.current_value.toFixed(2)}</div>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Recent Orders */}
      <div className="bg-white rounded-xl border border-gray-200 p-6">
        <h2 className="text-2xl font-bold text-gray-900 mb-6">Recent Orders</h2>

        {orders.length === 0 ? (
          <div className="text-center py-12 text-gray-500">
            <p>No orders yet</p>
          </div>
        ) : (
          <div className="space-y-3">
            {orders.map((order) => (
              <div key={order.id} className="flex items-center justify-between p-4 bg-gray-50 rounded-lg">
                <div className="flex items-center gap-4">
                  <div className={`px-3 py-1 rounded-full text-sm font-semibold ${
                    order.order_type === 'buy' ? 'bg-green-100 text-green-700' : 'bg-red-100 text-red-700'
                  }`}>
                    {order.order_type.toUpperCase()}
                  </div>
                  <div>
                    <div className="font-bold text-gray-900">{order.market_symbol}</div>
                    <div className="text-sm text-gray-500">
                      {new Date(order.timestamp).toLocaleString()}
                    </div>
                  </div>
                </div>

                <div className="text-right">
                  <div className="font-bold text-gray-900">{order.units.toFixed(2)} units</div>
                  <div className="text-sm text-gray-500">@ ${order.price_per_unit.toFixed(2)}</div>
                </div>

                <div className="text-right">
                  <div className="text-lg font-bold text-gray-900">${order.total_cost.toFixed(2)}</div>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
};

// ============================================================================
// MAIN APP
// ============================================================================

function App() {
  const [currentUser, setCurrentUser] = useState(null);
  const [markets, setMarkets] = useState([]);
  const [loading, setLoading] = useState(true);

  // Auto-login demo user
  useEffect(() => {
    const loginDemoUser = async () => {
      try {
        const response = await fetch(`${API_URL}/auth/login`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ email: 'demo@marketplace.com', password: 'demo' })
        });

        const data = await response.json();
        if (data.success) {
          setCurrentUser(data.user);
        }
      } catch (error) {
        console.error('Auto-login failed:', error);
      }
    };

    loginDemoUser();
  }, []);

  // Fetch markets
  useEffect(() => {
    const fetchMarkets = async () => {
      try {
        const response = await fetch(`${API_URL}/markets`);
        const data = await response.json();
        setMarkets(data.markets);
      } catch (error) {
        console.error('Error fetching markets:', error);
      } finally {
        setLoading(false);
      }
    };

    fetchMarkets();
    const interval = setInterval(fetchMarkets, 15000); // Refresh every 15s
    return () => clearInterval(interval);
  }, []);

  const handleUserUpdate = async () => {
    if (!currentUser) return;

    try {
      const response = await fetch(`${API_URL}/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: currentUser.email })
      });

      const data = await response.json();
      if (data.success) {
        setCurrentUser(data.user);
      }
    } catch (error) {
      console.error('Error updating user:', error);
    }
  };

  return (
    <Router>
      <div className="min-h-screen bg-gray-50">
        <Navigation currentUser={currentUser} />

        <Routes>
          <Route path="/" element={<HomePage markets={markets} loading={loading} />} />
          <Route
            path="/market/:symbol"
            element={<MarketDetailPage currentUser={currentUser} onUserUpdate={handleUserUpdate} />}
          />
          <Route
            path="/portfolio"
            element={<PortfolioPage currentUser={currentUser} onUserUpdate={handleUserUpdate} />}
          />
        </Routes>
      </div>
    </Router>
  );
}

export default App;
