// HFT Scalping Strategy - Order Book Imbalance Based
// LEGACY: Single-file implementation (kept for reference)
// New modular implementation is in Data/, Core/, Backtest/, UI/ directories

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace HftScalpingStrategy.Legacy
{
    #region Enums and Constants

    public enum Side
    {
        Buy,
        Sell
    }

    public enum OrderType
    {
        Market,
        AggressiveLimit
    }

    public enum OrderStatus
    {
        Pending,
        Filled,
        PartiallyFilled,
        Cancelled,
        Rejected
    }

    public enum PositionStatus
    {
        Open,
        ClosedTakeProfit,
        ClosedStopLoss,
        ClosedTimeout,
        ClosedManual
    }

    public static class StrategyConstants
    {
        public const int DefaultTopLevels = 5;
        public const int ExtendedTopLevels = 10;
        public const double DefaultImbalanceThreshold = 0.6;
        public const double StrongImbalanceThreshold = 0.75;
        public const int MaxHoldingTimeMs = 5000;
        public const int TicksForTakeProfit = 1;
        public const int TicksForStopLoss = 1;
        public const double DefaultCapitalPercentage = 0.02;
        public const double MaxCapitalPercentage = 0.05;
    }

    #endregion

    #region Market Data Models

    public class OrderBookLevel
    {
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public int OrderCount { get; set; }
        public long Timestamp { get; set; }

        public OrderBookLevel(decimal price, decimal quantity, int orderCount = 1, long timestamp = 0)
        {
            Price = price;
            Quantity = quantity;
            OrderCount = orderCount;
            Timestamp = timestamp;
        }

        public decimal TotalValue => Price * Quantity;
    }

    public class OrderBook
    {
        public string Symbol { get; set; }
        public long Timestamp { get; set; }
        public long SequenceNumber { get; set; }
        public decimal TickSize { get; set; }

        private readonly List<OrderBookLevel> _bids = new List<OrderBookLevel>();
        private readonly List<OrderBookLevel> _asks = new List<OrderBookLevel>();

        public IReadOnlyList<OrderBookLevel> Bids => _bids;
        public IReadOnlyList<OrderBookLevel> Asks => _asks;

        public decimal BestBid => _bids.Count > 0 ? _bids[0].Price : 0;
        public decimal BestAsk => _asks.Count > 0 ? _asks[0].Price : 0;
        public decimal MidPrice => (BestBid + BestAsk) / 2;
        public decimal Spread => BestAsk - BestBid;

        public OrderBook(string symbol, decimal tickSize)
        {
            Symbol = symbol;
            TickSize = tickSize;
        }

        public void UpdateBids(IEnumerable<OrderBookLevel> bids)
        {
            _bids.Clear();
            _bids.AddRange(bids.OrderByDescending(b => b.Price));
        }

        public void UpdateAsks(IEnumerable<OrderBookLevel> asks)
        {
            _asks.Clear();
            _asks.AddRange(asks.OrderBy(a => a.Price));
        }

        public void SetLevel(Side side, decimal price, decimal quantity, int orderCount = 1)
        {
            var levels = side == Side.Buy ? _bids : _asks;
            var existing = levels.FirstOrDefault(l => l.Price == price);

            if (quantity <= 0)
            {
                if (existing != null) levels.Remove(existing);
            }
            else if (existing != null)
            {
                existing.Quantity = quantity;
                existing.OrderCount = orderCount;
                existing.Timestamp = Timestamp;
            }
            else
            {
                levels.Add(new OrderBookLevel(price, quantity, orderCount, Timestamp));
                if (side == Side.Buy)
                    _bids.Sort((a, b) => b.Price.CompareTo(a.Price));
                else
                    _asks.Sort((a, b) => a.Price.CompareTo(b.Price));
            }
        }

        public List<OrderBookLevel> GetTopBids(int count) =>
            _bids.Take(Math.Min(count, _bids.Count)).ToList();

        public List<OrderBookLevel> GetTopAsks(int count) =>
            _asks.Take(Math.Min(count, _asks.Count)).ToList();

        public OrderBook Clone()
        {
            var clone = new OrderBook(Symbol, TickSize)
            {
                Timestamp = Timestamp,
                SequenceNumber = SequenceNumber
            };
            clone.UpdateBids(_bids.Select(b => new OrderBookLevel(b.Price, b.Quantity, b.OrderCount, b.Timestamp)));
            clone.UpdateAsks(_asks.Select(a => new OrderBookLevel(a.Price, a.Quantity, a.OrderCount, a.Timestamp)));
            return clone;
        }
    }

    public class OrderBookUpdate
    {
        public string Symbol { get; set; }
        public long Timestamp { get; set; }
        public long SequenceNumber { get; set; }
        public bool IsSnapshot { get; set; }
        public List<OrderBookLevel> BidUpdates { get; set; } = new List<OrderBookLevel>();
        public List<OrderBookLevel> AskUpdates { get; set; } = new List<OrderBookLevel>();
    }

    #endregion

    #region Market Data Ingestion

    public class MarketDataFeed
    {
        private readonly Dictionary<string, OrderBook> _orderBooks = new Dictionary<string, OrderBook>();
        private readonly object _lock = new object();
        private long _lastSequenceNumber;

        public event EventHandler<OrderBookEventArgs> OnOrderBookUpdate;
        public event EventHandler<string> OnError;

        public MarketDataFeed() { }

        public void RegisterSymbol(string symbol, decimal tickSize)
        {
            lock (_lock)
            {
                if (!_orderBooks.ContainsKey(symbol))
                {
                    _orderBooks[symbol] = new OrderBook(symbol, tickSize);
                }
            }
        }

        public void ProcessUpdate(OrderBookUpdate update)
        {
            if (update == null) return;

            lock (_lock)
            {
                if (!_orderBooks.TryGetValue(update.Symbol, out var orderBook))
                {
                    OnError?.Invoke(this, $"Unknown symbol: {update.Symbol}");
                    return;
                }

                // Detect sequence gaps
                if (update.SequenceNumber <= _lastSequenceNumber && !update.IsSnapshot)
                {
                    OnError?.Invoke(this, $"Sequence gap detected: expected > {_lastSequenceNumber}, got {update.SequenceNumber}");
                    return;
                }

                _lastSequenceNumber = update.SequenceNumber;
                orderBook.Timestamp = update.Timestamp;
                orderBook.SequenceNumber = update.SequenceNumber;

                if (update.IsSnapshot)
                {
                    orderBook.UpdateBids(update.BidUpdates);
                    orderBook.UpdateAsks(update.AskUpdates);
                }
                else
                {
                    foreach (var bid in update.BidUpdates)
                        orderBook.SetLevel(Side.Buy, bid.Price, bid.Quantity, bid.OrderCount);
                    foreach (var ask in update.AskUpdates)
                        orderBook.SetLevel(Side.Sell, ask.Price, ask.Quantity, ask.OrderCount);
                }

                OnOrderBookUpdate?.Invoke(this, new OrderBookEventArgs(orderBook.Clone()));
            }
        }

        public OrderBook GetOrderBook(string symbol)
        {
            lock (_lock)
            {
                return _orderBooks.TryGetValue(symbol, out var book) ? book.Clone() : null;
            }
        }
    }

    public class OrderBookEventArgs : EventArgs
    {
        public OrderBook OrderBook { get; }
        public OrderBookEventArgs(OrderBook orderBook) => OrderBook = orderBook;
    }

    #endregion

    #region Signal Generator

    public class ImbalanceSignal
    {
        public string Symbol { get; set; }
        public long Timestamp { get; set; }
        public decimal BuySideAvg { get; set; }
        public decimal SellSideAvg { get; set; }
        public decimal ImbalanceRatio { get; set; }
        public Side? Direction { get; set; }
        public double Strength { get; set; }
        public bool IsValid { get; set; }
        public decimal EntryPrice { get; set; }
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }

        // Extended analysis (top 10 levels)
        public decimal BuySideAvgExtended { get; set; }
        public decimal SellSideAvgExtended { get; set; }
        public decimal ImbalanceRatioExtended { get; set; }
        public Side? DirectionExtended { get; set; }
        public bool DirectionsAgree { get; set; }
    }

    public class SignalGeneratorConfig
    {
        public int TopLevels { get; set; } = StrategyConstants.DefaultTopLevels;
        public int ExtendedLevels { get; set; } = StrategyConstants.ExtendedTopLevels;
        public double ImbalanceThreshold { get; set; } = StrategyConstants.DefaultImbalanceThreshold;
        public double StrongImbalanceThreshold { get; set; } = StrategyConstants.StrongImbalanceThreshold;
        public bool RequireDirectionAgreement { get; set; } = false;
        public bool UseExtendedLevels { get; set; } = true;
    }

    public class SignalGenerator
    {
        private readonly SignalGeneratorConfig _config;

        public event EventHandler<SignalEventArgs> OnSignal;

        public SignalGenerator(SignalGeneratorConfig config = null)
        {
            _config = config ?? new SignalGeneratorConfig();
        }

        public ImbalanceSignal CalculateSignal(OrderBook orderBook)
        {
            if (orderBook == null || orderBook.Bids.Count < _config.TopLevels || orderBook.Asks.Count < _config.TopLevels)
            {
                return new ImbalanceSignal { IsValid = false };
            }

            var signal = new ImbalanceSignal
            {
                Symbol = orderBook.Symbol,
                Timestamp = orderBook.Timestamp
            };

            // Calculate primary imbalance (top N levels)
            var topBids = orderBook.GetTopBids(_config.TopLevels);
            var topAsks = orderBook.GetTopAsks(_config.TopLevels);

            signal.BuySideAvg = CalculateWeightedAverage(topBids);
            signal.SellSideAvg = CalculateWeightedAverage(topAsks);

            decimal totalVolume = signal.BuySideAvg + signal.SellSideAvg;
            if (totalVolume == 0)
            {
                signal.IsValid = false;
                return signal;
            }

            signal.ImbalanceRatio = signal.BuySideAvg / totalVolume;

            // Determine direction from primary imbalance
            if (signal.ImbalanceRatio >= (decimal)_config.ImbalanceThreshold)
            {
                signal.Direction = Side.Buy;
                signal.Strength = (double)(signal.ImbalanceRatio - 0.5m) * 2;
            }
            else if (signal.ImbalanceRatio <= (decimal)(1 - _config.ImbalanceThreshold))
            {
                signal.Direction = Side.Sell;
                signal.Strength = (double)(0.5m - signal.ImbalanceRatio) * 2;
            }
            else
            {
                signal.Direction = null;
                signal.Strength = 0;
            }

            // Calculate extended imbalance if enabled
            if (_config.UseExtendedLevels && orderBook.Bids.Count >= _config.ExtendedLevels && orderBook.Asks.Count >= _config.ExtendedLevels)
            {
                var extendedBids = orderBook.GetTopBids(_config.ExtendedLevels);
                var extendedAsks = orderBook.GetTopAsks(_config.ExtendedLevels);

                signal.BuySideAvgExtended = CalculateWeightedAverage(extendedBids);
                signal.SellSideAvgExtended = CalculateWeightedAverage(extendedAsks);

                decimal extendedTotal = signal.BuySideAvgExtended + signal.SellSideAvgExtended;
                if (extendedTotal > 0)
                {
                    signal.ImbalanceRatioExtended = signal.BuySideAvgExtended / extendedTotal;

                    if (signal.ImbalanceRatioExtended >= (decimal)_config.ImbalanceThreshold)
                        signal.DirectionExtended = Side.Buy;
                    else if (signal.ImbalanceRatioExtended <= (decimal)(1 - _config.ImbalanceThreshold))
                        signal.DirectionExtended = Side.Sell;
                }

                signal.DirectionsAgree = signal.Direction == signal.DirectionExtended;
            }
            else
            {
                signal.DirectionsAgree = true; // No extended check, assume agreement
            }

            // Determine if signal is valid
            signal.IsValid = signal.Direction.HasValue;
            if (_config.RequireDirectionAgreement && !signal.DirectionsAgree)
            {
                signal.IsValid = false;
            }

            // Calculate entry, TP, and SL prices
            if (signal.IsValid && signal.Direction.HasValue)
            {
                decimal tickSize = orderBook.TickSize;

                if (signal.Direction == Side.Buy)
                {
                    // Aggressive entry at best ask (or slightly above)
                    signal.EntryPrice = orderBook.BestAsk;
                    signal.TakeProfitPrice = signal.EntryPrice + (tickSize * StrategyConstants.TicksForTakeProfit);
                    signal.StopLossPrice = signal.EntryPrice - (tickSize * StrategyConstants.TicksForStopLoss);
                }
                else
                {
                    // Aggressive entry at best bid (or slightly below)
                    signal.EntryPrice = orderBook.BestBid;
                    signal.TakeProfitPrice = signal.EntryPrice - (tickSize * StrategyConstants.TicksForTakeProfit);
                    signal.StopLossPrice = signal.EntryPrice + (tickSize * StrategyConstants.TicksForStopLoss);
                }
            }

            if (signal.IsValid)
            {
                OnSignal?.Invoke(this, new SignalEventArgs(signal));
            }

            return signal;
        }

        private decimal CalculateWeightedAverage(List<OrderBookLevel> levels)
        {
            if (levels.Count == 0) return 0;

            // Weight by inverse distance from best price (closer levels weighted more)
            decimal totalWeightedQuantity = 0;
            decimal totalWeight = 0;

            for (int i = 0; i < levels.Count; i++)
            {
                decimal weight = 1.0m / (i + 1); // Inverse weighting by level
                totalWeightedQuantity += levels[i].Quantity * weight;
                totalWeight += weight;
            }

            return totalWeight > 0 ? totalWeightedQuantity / totalWeight : 0;
        }
    }

    public class SignalEventArgs : EventArgs
    {
        public ImbalanceSignal Signal { get; }
        public SignalEventArgs(ImbalanceSignal signal) => Signal = signal;
    }

    #endregion

    #region Position Sizing

    public class PositionSizerConfig
    {
        public decimal TotalCapital { get; set; } = 100000m;
        public double BaseCapitalPercentage { get; set; } = StrategyConstants.DefaultCapitalPercentage;
        public double MaxCapitalPercentage { get; set; } = StrategyConstants.MaxCapitalPercentage;
        public bool ScaleWithStrength { get; set; } = true;
        public decimal MinPositionSize { get; set; } = 1m;
        public decimal MaxPositionSize { get; set; } = 1000m;
        public decimal LotSize { get; set; } = 1m; // Minimum tradeable unit
    }

    public class PositionSizer
    {
        private readonly PositionSizerConfig _config;

        public PositionSizer(PositionSizerConfig config = null)
        {
            _config = config ?? new PositionSizerConfig();
        }

        public decimal CalculatePositionSize(ImbalanceSignal signal, decimal currentPrice)
        {
            if (!signal.IsValid || currentPrice <= 0)
                return 0;

            // Base position size from capital percentage
            double capitalPercentage = _config.BaseCapitalPercentage;

            // Scale with imbalance strength if enabled
            if (_config.ScaleWithStrength && signal.Strength > 0)
            {
                // Linear scaling between base and max percentage based on strength
                double strengthFactor = Math.Min(signal.Strength, 1.0);
                capitalPercentage = _config.BaseCapitalPercentage +
                    (strengthFactor * (_config.MaxCapitalPercentage - _config.BaseCapitalPercentage));
            }

            decimal positionValue = _config.TotalCapital * (decimal)capitalPercentage;
            decimal rawSize = positionValue / currentPrice;

            // Round to lot size
            decimal roundedSize = Math.Floor(rawSize / _config.LotSize) * _config.LotSize;

            // Apply min/max constraints
            roundedSize = Math.Max(_config.MinPositionSize, roundedSize);
            roundedSize = Math.Min(_config.MaxPositionSize, roundedSize);

            return roundedSize;
        }

        public void UpdateCapital(decimal newCapital)
        {
            if (newCapital > 0)
            {
                // Note: In production, would use thread-safe update
                // For now, config should be treated as immutable after initialization
            }
        }
    }

    #endregion

    #region Order Models

    public class Order
    {
        public string OrderId { get; set; }
        public string Symbol { get; set; }
        public Side Side { get; set; }
        public OrderType Type { get; set; }
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public decimal FilledQuantity { get; set; }
        public decimal AverageFilledPrice { get; set; }
        public OrderStatus Status { get; set; }
        public long CreateTime { get; set; }
        public long UpdateTime { get; set; }
        public string ClientOrderId { get; set; }
        public string ParentOrderId { get; set; } // For TP/SL orders linked to entry
        public bool IsTakeProfit { get; set; }
        public bool IsStopLoss { get; set; }

        public decimal RemainingQuantity => Quantity - FilledQuantity;
        public bool IsFullyFilled => FilledQuantity >= Quantity;
    }

    public class Position
    {
        public string PositionId { get; set; }
        public string Symbol { get; set; }
        public Side Side { get; set; }
        public decimal Quantity { get; set; }
        public decimal EntryPrice { get; set; }
        public decimal CurrentPrice { get; set; }
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }
        public long EntryTime { get; set; }
        public long ExitTime { get; set; }
        public decimal ExitPrice { get; set; }
        public PositionStatus Status { get; set; }
        public decimal RealizedPnL { get; set; }

        public string EntryOrderId { get; set; }
        public string TakeProfitOrderId { get; set; }
        public string StopLossOrderId { get; set; }

        public decimal UnrealizedPnL
        {
            get
            {
                if (Status != PositionStatus.Open) return 0;
                decimal priceDiff = CurrentPrice - EntryPrice;
                return Side == Side.Buy ? priceDiff * Quantity : -priceDiff * Quantity;
            }
        }

        public long HoldingTimeMs => Status == PositionStatus.Open
            ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - EntryTime
            : ExitTime - EntryTime;
    }

    #endregion

    #region Broker Interface

    public interface IBrokerApi
    {
        // Connection management
        Task<bool> ConnectAsync();
        Task DisconnectAsync();
        bool IsConnected { get; }

        // Order management
        Task<Order> SubmitOrderAsync(Order order);
        Task<bool> CancelOrderAsync(string orderId);
        Task<Order> ModifyOrderAsync(string orderId, decimal? newPrice, decimal? newQuantity);
        Task<Order> GetOrderStatusAsync(string orderId);

        // Position management
        Task<List<Position>> GetOpenPositionsAsync(string symbol = null);
        Task<Position> ClosePositionAsync(string positionId, OrderType orderType = OrderType.Market);

        // Account info
        Task<decimal> GetAccountBalanceAsync();
        Task<decimal> GetBuyingPowerAsync();

        // Market data (for fills and current prices)
        Task<decimal> GetCurrentPriceAsync(string symbol);

        // Events
        event EventHandler<OrderUpdateEventArgs> OnOrderUpdate;
        event EventHandler<PositionUpdateEventArgs> OnPositionUpdate;
        event EventHandler<string> OnError;
    }

    public class OrderUpdateEventArgs : EventArgs
    {
        public Order Order { get; }
        public OrderUpdateEventArgs(Order order) => Order = order;
    }

    public class PositionUpdateEventArgs : EventArgs
    {
        public Position Position { get; }
        public PositionUpdateEventArgs(Position position) => Position = position;
    }

    // Stub implementation for backtesting and development
    public class StubBrokerApi : IBrokerApi
    {
        private bool _isConnected;
        private readonly Dictionary<string, Order> _orders = new Dictionary<string, Order>();
        private readonly Dictionary<string, Position> _positions = new Dictionary<string, Position>();
        private decimal _accountBalance = 100000m;
        private int _orderIdCounter;
        private readonly object _lock = new object();

        // Simulated latency in milliseconds
        public int SimulatedLatencyMs { get; set; } = 1;

        // Simulated fill rate (1.0 = always fill)
        public double FillRate { get; set; } = 1.0;

        // Current market prices for simulation
        private readonly Dictionary<string, decimal> _currentPrices = new Dictionary<string, decimal>();

        public bool IsConnected => _isConnected;

        public event EventHandler<OrderUpdateEventArgs> OnOrderUpdate;
        public event EventHandler<PositionUpdateEventArgs> OnPositionUpdate;
        public event EventHandler<string> OnError;

        public void SetCurrentPrice(string symbol, decimal price)
        {
            lock (_lock)
            {
                _currentPrices[symbol] = price;
                CheckStopOrders(symbol, price);
            }
        }

        public async Task<bool> ConnectAsync()
        {
            await Task.Delay(SimulatedLatencyMs);
            _isConnected = true;
            return true;
        }

        public async Task DisconnectAsync()
        {
            await Task.Delay(SimulatedLatencyMs);
            _isConnected = false;
        }

        public async Task<Order> SubmitOrderAsync(Order order)
        {
            await Task.Delay(SimulatedLatencyMs);

            lock (_lock)
            {
                order.OrderId = $"ORD-{++_orderIdCounter:D6}";
                order.CreateTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                order.Status = OrderStatus.Pending;

                // Simulate fill
                if (ShouldFill())
                {
                    decimal fillPrice = order.Type == OrderType.Market
                        ? GetCurrentPriceInternal(order.Symbol)
                        : order.Price;

                    order.Status = OrderStatus.Filled;
                    order.FilledQuantity = order.Quantity;
                    order.AverageFilledPrice = fillPrice;
                    order.UpdateTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                    // Create or update position
                    UpdatePositionFromFill(order);
                }
                else
                {
                    order.Status = OrderStatus.Rejected;
                }

                _orders[order.OrderId] = order;
                OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(order));

                return order;
            }
        }

        private void UpdatePositionFromFill(Order order)
        {
            // Check if this is a TP/SL order closing a position
            if (!string.IsNullOrEmpty(order.ParentOrderId))
            {
                var position = _positions.Values.FirstOrDefault(p =>
                    p.EntryOrderId == order.ParentOrderId && p.Status == PositionStatus.Open);

                if (position != null)
                {
                    ClosePositionInternal(position, order.AverageFilledPrice,
                        order.IsTakeProfit ? PositionStatus.ClosedTakeProfit :
                        order.IsStopLoss ? PositionStatus.ClosedStopLoss :
                        PositionStatus.ClosedManual);
                }
                return;
            }

            // New position from entry order
            var newPosition = new Position
            {
                PositionId = $"POS-{order.OrderId}",
                Symbol = order.Symbol,
                Side = order.Side,
                Quantity = order.FilledQuantity,
                EntryPrice = order.AverageFilledPrice,
                CurrentPrice = order.AverageFilledPrice,
                EntryTime = order.UpdateTime,
                Status = PositionStatus.Open,
                EntryOrderId = order.OrderId
            };

            _positions[newPosition.PositionId] = newPosition;
            OnPositionUpdate?.Invoke(this, new PositionUpdateEventArgs(newPosition));
        }

        private void ClosePositionInternal(Position position, decimal exitPrice, PositionStatus status)
        {
            position.ExitPrice = exitPrice;
            position.ExitTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            position.Status = status;

            decimal priceDiff = exitPrice - position.EntryPrice;
            position.RealizedPnL = position.Side == Side.Buy
                ? priceDiff * position.Quantity
                : -priceDiff * position.Quantity;

            _accountBalance += position.RealizedPnL;
            OnPositionUpdate?.Invoke(this, new PositionUpdateEventArgs(position));
        }

        private void CheckStopOrders(string symbol, decimal currentPrice)
        {
            foreach (var position in _positions.Values.Where(p => p.Symbol == symbol && p.Status == PositionStatus.Open))
            {
                position.CurrentPrice = currentPrice;

                bool hitTakeProfit = position.Side == Side.Buy
                    ? currentPrice >= position.TakeProfitPrice
                    : currentPrice <= position.TakeProfitPrice;

                bool hitStopLoss = position.Side == Side.Buy
                    ? currentPrice <= position.StopLossPrice
                    : currentPrice >= position.StopLossPrice;

                if (hitTakeProfit && position.TakeProfitPrice > 0)
                {
                    ClosePositionInternal(position, position.TakeProfitPrice, PositionStatus.ClosedTakeProfit);
                }
                else if (hitStopLoss && position.StopLossPrice > 0)
                {
                    ClosePositionInternal(position, position.StopLossPrice, PositionStatus.ClosedStopLoss);
                }
            }
        }

        public async Task<bool> CancelOrderAsync(string orderId)
        {
            await Task.Delay(SimulatedLatencyMs);

            lock (_lock)
            {
                if (_orders.TryGetValue(orderId, out var order) && order.Status == OrderStatus.Pending)
                {
                    order.Status = OrderStatus.Cancelled;
                    order.UpdateTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(order));
                    return true;
                }
                return false;
            }
        }

        public async Task<Order> ModifyOrderAsync(string orderId, decimal? newPrice, decimal? newQuantity)
        {
            await Task.Delay(SimulatedLatencyMs);

            lock (_lock)
            {
                if (_orders.TryGetValue(orderId, out var order) && order.Status == OrderStatus.Pending)
                {
                    if (newPrice.HasValue) order.Price = newPrice.Value;
                    if (newQuantity.HasValue) order.Quantity = newQuantity.Value;
                    order.UpdateTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(order));
                    return order;
                }
                return null;
            }
        }

        public Task<Order> GetOrderStatusAsync(string orderId)
        {
            lock (_lock)
            {
                _orders.TryGetValue(orderId, out var order);
                return Task.FromResult(order);
            }
        }

        public Task<List<Position>> GetOpenPositionsAsync(string symbol = null)
        {
            lock (_lock)
            {
                var positions = _positions.Values
                    .Where(p => p.Status == PositionStatus.Open)
                    .Where(p => symbol == null || p.Symbol == symbol)
                    .ToList();
                return Task.FromResult(positions);
            }
        }

        public async Task<Position> ClosePositionAsync(string positionId, OrderType orderType = OrderType.Market)
        {
            await Task.Delay(SimulatedLatencyMs);

            lock (_lock)
            {
                if (_positions.TryGetValue(positionId, out var position) && position.Status == PositionStatus.Open)
                {
                    decimal exitPrice = GetCurrentPriceInternal(position.Symbol);
                    ClosePositionInternal(position, exitPrice, PositionStatus.ClosedManual);
                    return position;
                }
                return null;
            }
        }

        public Task<decimal> GetAccountBalanceAsync() => Task.FromResult(_accountBalance);

        public Task<decimal> GetBuyingPowerAsync() => Task.FromResult(_accountBalance);

        public Task<decimal> GetCurrentPriceAsync(string symbol)
        {
            lock (_lock)
            {
                return Task.FromResult(GetCurrentPriceInternal(symbol));
            }
        }

        private decimal GetCurrentPriceInternal(string symbol)
        {
            return _currentPrices.TryGetValue(symbol, out var price) ? price : 100m;
        }

        private bool ShouldFill()
        {
            return new Random().NextDouble() <= FillRate;
        }

        // Helper method to close positions by timeout
        public void CheckTimeouts(long currentTimeMs)
        {
            lock (_lock)
            {
                foreach (var position in _positions.Values.Where(p => p.Status == PositionStatus.Open).ToList())
                {
                    if (currentTimeMs - position.EntryTime >= StrategyConstants.MaxHoldingTimeMs)
                    {
                        decimal exitPrice = GetCurrentPriceInternal(position.Symbol);
                        ClosePositionInternal(position, exitPrice, PositionStatus.ClosedTimeout);
                    }
                }
            }
        }
    }

    #endregion

    #region Order Management System

    public class OrderManagerConfig
    {
        public bool UseAggressiveLimitOrders { get; set; } = true;
        public int AggressiveLimitOffsetTicks { get; set; } = 0; // 0 = at best price, 1 = one tick through
        public int MaxHoldingTimeMs { get; set; } = StrategyConstants.MaxHoldingTimeMs;
        public bool AutoSetTpSl { get; set; } = true;
        public int TpTicks { get; set; } = StrategyConstants.TicksForTakeProfit;
        public int SlTicks { get; set; } = StrategyConstants.TicksForStopLoss;
    }

    public class OrderManager
    {
        private readonly IBrokerApi _broker;
        private readonly OrderManagerConfig _config;
        private readonly Dictionary<string, Position> _activePositions = new Dictionary<string, Position>();
        private readonly Dictionary<string, Timer> _timeoutTimers = new Dictionary<string, Timer>();
        private readonly object _lock = new object();

        public event EventHandler<TradeCompletedEventArgs> OnTradeCompleted;
        public event EventHandler<string> OnError;

        public OrderManager(IBrokerApi broker, OrderManagerConfig config = null)
        {
            _broker = broker ?? throw new ArgumentNullException(nameof(broker));
            _config = config ?? new OrderManagerConfig();

            _broker.OnOrderUpdate += HandleOrderUpdate;
            _broker.OnPositionUpdate += HandlePositionUpdate;
        }

        public async Task<Order> EnterPositionAsync(ImbalanceSignal signal, decimal quantity, decimal tickSize)
        {
            if (!signal.IsValid || !signal.Direction.HasValue || quantity <= 0)
            {
                OnError?.Invoke(this, "Invalid signal or quantity for position entry");
                return null;
            }

            // Calculate entry price
            decimal entryPrice = signal.EntryPrice;
            if (_config.UseAggressiveLimitOrders && _config.AggressiveLimitOffsetTicks > 0)
            {
                // Make limit more aggressive by crossing the spread
                entryPrice = signal.Direction == Side.Buy
                    ? entryPrice + (tickSize * _config.AggressiveLimitOffsetTicks)
                    : entryPrice - (tickSize * _config.AggressiveLimitOffsetTicks);
            }

            var order = new Order
            {
                Symbol = signal.Symbol,
                Side = signal.Direction.Value,
                Type = _config.UseAggressiveLimitOrders ? OrderType.AggressiveLimit : OrderType.Market,
                Price = entryPrice,
                Quantity = quantity,
                ClientOrderId = $"ENTRY-{signal.Timestamp}-{Guid.NewGuid():N}"
            };

            try
            {
                var submittedOrder = await _broker.SubmitOrderAsync(order);

                if (submittedOrder.Status == OrderStatus.Filled)
                {
                    // Track position with TP/SL
                    var position = new Position
                    {
                        PositionId = $"POS-{submittedOrder.OrderId}",
                        Symbol = signal.Symbol,
                        Side = signal.Direction.Value,
                        Quantity = submittedOrder.FilledQuantity,
                        EntryPrice = submittedOrder.AverageFilledPrice,
                        CurrentPrice = submittedOrder.AverageFilledPrice,
                        TakeProfitPrice = signal.TakeProfitPrice,
                        StopLossPrice = signal.StopLossPrice,
                        EntryTime = submittedOrder.UpdateTime,
                        Status = PositionStatus.Open,
                        EntryOrderId = submittedOrder.OrderId
                    };

                    lock (_lock)
                    {
                        _activePositions[position.PositionId] = position;

                        // Set timeout timer
                        var timer = new Timer(
                            _ => HandlePositionTimeout(position.PositionId),
                            null,
                            _config.MaxHoldingTimeMs,
                            Timeout.Infinite);
                        _timeoutTimers[position.PositionId] = timer;
                    }

                    // Submit bracket orders for TP/SL if broker supports
                    // Note: In production, would submit OCO (one-cancels-other) orders
                    // For now, the stub broker handles TP/SL internally
                }

                return submittedOrder;
            }
            catch (Exception ex)
            {
                OnError?.Invoke(this, $"Order submission failed: {ex.Message}");
                return null;
            }
        }

        public async Task ClosePositionAsync(string positionId, string reason = "Manual")
        {
            Position position;
            lock (_lock)
            {
                if (!_activePositions.TryGetValue(positionId, out position))
                    return;
            }

            try
            {
                await _broker.ClosePositionAsync(positionId);
            }
            catch (Exception ex)
            {
                OnError?.Invoke(this, $"Failed to close position {positionId}: {ex.Message}");
            }
        }

        public bool HasOpenPosition(string symbol)
        {
            lock (_lock)
            {
                return _activePositions.Values.Any(p => p.Symbol == symbol && p.Status == PositionStatus.Open);
            }
        }

        public int GetOpenPositionCount()
        {
            lock (_lock)
            {
                return _activePositions.Values.Count(p => p.Status == PositionStatus.Open);
            }
        }

        private void HandlePositionTimeout(string positionId)
        {
            Task.Run(async () =>
            {
                try
                {
                    await ClosePositionAsync(positionId, "Timeout");
                }
                catch (Exception ex)
                {
                    OnError?.Invoke(this, $"Timeout close failed: {ex.Message}");
                }
            });
        }

        private void HandleOrderUpdate(object sender, OrderUpdateEventArgs e)
        {
            // Handle order fills and updates
            // In production, would update internal state and emit events
        }

        private void HandlePositionUpdate(object sender, PositionUpdateEventArgs e)
        {
            if (e.Position.Status != PositionStatus.Open)
            {
                lock (_lock)
                {
                    if (_activePositions.ContainsKey(e.Position.PositionId))
                    {
                        _activePositions[e.Position.PositionId] = e.Position;

                        // Cancel timeout timer
                        if (_timeoutTimers.TryGetValue(e.Position.PositionId, out var timer))
                        {
                            timer.Dispose();
                            _timeoutTimers.Remove(e.Position.PositionId);
                        }
                    }
                }

                OnTradeCompleted?.Invoke(this, new TradeCompletedEventArgs(e.Position));
            }
        }
    }

    public class TradeCompletedEventArgs : EventArgs
    {
        public Position Position { get; }
        public TradeCompletedEventArgs(Position position) => Position = position;
    }

    #endregion

    #region Risk Manager

    public class RiskManagerConfig
    {
        public bool AllowPyramiding { get; set; } = false;
        public int MaxConcurrentPositions { get; set; } = 1;
        public int MaxTradesPerMinute { get; set; } = 10;
        public decimal MaxDailyLoss { get; set; } = 1000m;
        public decimal MaxPositionValue { get; set; } = 10000m;
        public TimeSpan CooldownAfterLoss { get; set; } = TimeSpan.FromSeconds(2);
    }

    public class RiskManager
    {
        private readonly RiskManagerConfig _config;
        private readonly OrderManager _orderManager;
        private readonly Queue<long> _recentTradeTimestamps = new Queue<long>();
        private decimal _dailyPnL;
        private long _lastLossTimestamp;
        private readonly object _lock = new object();

        public event EventHandler<string> OnRiskAlert;

        public RiskManager(OrderManager orderManager, RiskManagerConfig config = null)
        {
            _orderManager = orderManager ?? throw new ArgumentNullException(nameof(orderManager));
            _config = config ?? new RiskManagerConfig();

            _orderManager.OnTradeCompleted += HandleTradeCompleted;
        }

        public bool CanEnterPosition(string symbol, decimal positionValue, long currentTimeMs)
        {
            lock (_lock)
            {
                // Check pyramiding
                if (!_config.AllowPyramiding && _orderManager.HasOpenPosition(symbol))
                {
                    OnRiskAlert?.Invoke(this, $"Pyramiding blocked for {symbol}");
                    return false;
                }

                // Check concurrent positions
                if (_orderManager.GetOpenPositionCount() >= _config.MaxConcurrentPositions)
                {
                    OnRiskAlert?.Invoke(this, "Max concurrent positions reached");
                    return false;
                }

                // Check trade frequency
                CleanupOldTimestamps(currentTimeMs);
                if (_recentTradeTimestamps.Count >= _config.MaxTradesPerMinute)
                {
                    OnRiskAlert?.Invoke(this, "Max trades per minute exceeded");
                    return false;
                }

                // Check daily loss limit
                if (_dailyPnL <= -_config.MaxDailyLoss)
                {
                    OnRiskAlert?.Invoke(this, "Daily loss limit reached");
                    return false;
                }

                // Check position value
                if (positionValue > _config.MaxPositionValue)
                {
                    OnRiskAlert?.Invoke(this, $"Position value {positionValue} exceeds max {_config.MaxPositionValue}");
                    return false;
                }

                // Check cooldown after loss
                if (_lastLossTimestamp > 0 &&
                    currentTimeMs - _lastLossTimestamp < _config.CooldownAfterLoss.TotalMilliseconds)
                {
                    OnRiskAlert?.Invoke(this, "In cooldown period after loss");
                    return false;
                }

                return true;
            }
        }

        public void RecordTradeAttempt(long timestamp)
        {
            lock (_lock)
            {
                _recentTradeTimestamps.Enqueue(timestamp);
            }
        }

        public void ResetDailyStats()
        {
            lock (_lock)
            {
                _dailyPnL = 0;
                _recentTradeTimestamps.Clear();
            }
        }

        private void HandleTradeCompleted(object sender, TradeCompletedEventArgs e)
        {
            lock (_lock)
            {
                _dailyPnL += e.Position.RealizedPnL;

                if (e.Position.RealizedPnL < 0)
                {
                    _lastLossTimestamp = e.Position.ExitTime;
                }
            }
        }

        private void CleanupOldTimestamps(long currentTimeMs)
        {
            long oneMinuteAgo = currentTimeMs - 60000;
            while (_recentTradeTimestamps.Count > 0 && _recentTradeTimestamps.Peek() < oneMinuteAgo)
            {
                _recentTradeTimestamps.Dequeue();
            }
        }
    }

    #endregion

    #region Strategy Engine

    public class StrategyEngine
    {
        private readonly MarketDataFeed _marketData;
        private readonly SignalGenerator _signalGenerator;
        private readonly PositionSizer _positionSizer;
        private readonly OrderManager _orderManager;
        private readonly RiskManager _riskManager;
        private readonly string _symbol;
        private readonly decimal _tickSize;

        private bool _isRunning;
        private readonly object _lock = new object();

        public event EventHandler<string> OnLog;

        public StrategyEngine(
            string symbol,
            decimal tickSize,
            IBrokerApi broker,
            SignalGeneratorConfig signalConfig = null,
            PositionSizerConfig sizerConfig = null,
            OrderManagerConfig orderConfig = null,
            RiskManagerConfig riskConfig = null)
        {
            _symbol = symbol;
            _tickSize = tickSize;

            _marketData = new MarketDataFeed();
            _marketData.RegisterSymbol(symbol, tickSize);

            _signalGenerator = new SignalGenerator(signalConfig);
            _positionSizer = new PositionSizer(sizerConfig);
            _orderManager = new OrderManager(broker, orderConfig);
            _riskManager = new RiskManager(_orderManager, riskConfig);

            // Wire up events
            _marketData.OnOrderBookUpdate += HandleOrderBookUpdate;
            _signalGenerator.OnSignal += HandleSignal;
            _orderManager.OnTradeCompleted += HandleTradeCompleted;
            _riskManager.OnRiskAlert += (s, msg) => OnLog?.Invoke(this, $"[RISK] {msg}");
        }

        public void Start()
        {
            lock (_lock)
            {
                _isRunning = true;
                OnLog?.Invoke(this, $"Strategy started for {_symbol}");
            }
        }

        public void Stop()
        {
            lock (_lock)
            {
                _isRunning = false;
                OnLog?.Invoke(this, $"Strategy stopped for {_symbol}");
            }
        }

        public void ProcessMarketData(OrderBookUpdate update)
        {
            lock (_lock)
            {
                if (!_isRunning) return;
            }

            _marketData.ProcessUpdate(update);
        }

        private void HandleOrderBookUpdate(object sender, OrderBookEventArgs e)
        {
            lock (_lock)
            {
                if (!_isRunning) return;
            }

            // Generate signal from order book
            var signal = _signalGenerator.CalculateSignal(e.OrderBook);
        }

        private async void HandleSignal(object sender, SignalEventArgs e)
        {
            lock (_lock)
            {
                if (!_isRunning) return;
            }

            var signal = e.Signal;
            if (!signal.IsValid || !signal.Direction.HasValue)
                return;

            // Calculate position size
            decimal positionSize = _positionSizer.CalculatePositionSize(signal, signal.EntryPrice);
            if (positionSize <= 0)
                return;

            decimal positionValue = positionSize * signal.EntryPrice;

            // Check risk controls
            if (!_riskManager.CanEnterPosition(signal.Symbol, positionValue, signal.Timestamp))
                return;

            _riskManager.RecordTradeAttempt(signal.Timestamp);

            OnLog?.Invoke(this, $"[SIGNAL] {signal.Direction} {signal.Symbol} @ {signal.EntryPrice:F4}, " +
                $"Size: {positionSize}, Imbalance: {signal.ImbalanceRatio:P1}, Strength: {signal.Strength:P0}");

            // Execute entry
            var order = await _orderManager.EnterPositionAsync(signal, positionSize, _tickSize);

            if (order?.Status == OrderStatus.Filled)
            {
                OnLog?.Invoke(this, $"[ENTRY] Filled {order.FilledQuantity} @ {order.AverageFilledPrice:F4}");
            }
        }

        private void HandleTradeCompleted(object sender, TradeCompletedEventArgs e)
        {
            var p = e.Position;
            OnLog?.Invoke(this, $"[EXIT] {p.Status}: PnL={p.RealizedPnL:+0.00;-0.00}, " +
                $"Hold={p.HoldingTimeMs}ms, Entry={p.EntryPrice:F4}, Exit={p.ExitPrice:F4}");
        }
    }

    #endregion

    #region Backtest Engine

    public class BacktestConfig
    {
        public string Symbol { get; set; }
        public decimal TickSize { get; set; }
        public decimal InitialCapital { get; set; } = 100000m;
        public double CommissionPerTrade { get; set; } = 0.0001; // 1 bp per trade
        public double SlippageTicks { get; set; } = 0; // Additional slippage in ticks
    }

    public class BacktestResult
    {
        public int TotalTrades { get; set; }
        public int WinningTrades { get; set; }
        public int LosingTrades { get; set; }
        public int TimeoutTrades { get; set; }

        public decimal TotalPnL { get; set; }
        public decimal GrossPnL { get; set; }
        public decimal TotalCommissions { get; set; }

        public decimal MaxDrawdown { get; set; }
        public decimal MaxDrawdownPercent { get; set; }
        public decimal PeakEquity { get; set; }

        public double WinRate => TotalTrades > 0 ? (double)WinningTrades / TotalTrades : 0;
        public decimal AvgWin { get; set; }
        public decimal AvgLoss { get; set; }
        public decimal EvPerTrade => TotalTrades > 0 ? TotalPnL / TotalTrades : 0;
        public double ProfitFactor => AvgLoss != 0 ? (double)(AvgWin * WinningTrades) / (double)Math.Abs(AvgLoss * LosingTrades) : 0;

        public double AvgHoldTimeMs { get; set; }
        public double MinHoldTimeMs { get; set; }
        public double MaxHoldTimeMs { get; set; }

        public long StartTime { get; set; }
        public long EndTime { get; set; }
        public TimeSpan Duration => TimeSpan.FromMilliseconds(EndTime - StartTime);

        public List<Position> AllTrades { get; set; } = new List<Position>();
        public List<decimal> EquityCurve { get; set; } = new List<decimal>();

        public override string ToString()
        {
            return $@"
=== BACKTEST RESULTS ===
Period: {Duration.TotalHours:F1} hours
Total Trades: {TotalTrades}
  - Winners: {WinningTrades} ({WinRate:P1})
  - Losers: {LosingTrades}
  - Timeouts: {TimeoutTrades}

PnL Summary:
  - Gross PnL: {GrossPnL:+0.00;-0.00}
  - Commissions: {TotalCommissions:F2}
  - Net PnL: {TotalPnL:+0.00;-0.00}
  - EV per Trade: {EvPerTrade:+0.0000;-0.0000}

Risk Metrics:
  - Max Drawdown: {MaxDrawdown:F2} ({MaxDrawdownPercent:P2})
  - Profit Factor: {ProfitFactor:F2}
  - Avg Win: {AvgWin:+0.00;-0.00}
  - Avg Loss: {AvgLoss:+0.00;-0.00}

Hold Times:
  - Average: {AvgHoldTimeMs:F0}ms
  - Min: {MinHoldTimeMs:F0}ms
  - Max: {MaxHoldTimeMs:F0}ms
===========================";
        }
    }

    public class HistoricalOrderBookSnapshot
    {
        public long Timestamp { get; set; }
        public long SequenceNumber { get; set; }
        public List<OrderBookLevel> Bids { get; set; } = new List<OrderBookLevel>();
        public List<OrderBookLevel> Asks { get; set; } = new List<OrderBookLevel>();
    }

    public class BacktestEngine
    {
        private readonly BacktestConfig _config;
        private readonly SignalGeneratorConfig _signalConfig;
        private readonly PositionSizerConfig _sizerConfig;
        private readonly OrderManagerConfig _orderConfig;
        private readonly RiskManagerConfig _riskConfig;

        private StubBrokerApi _broker;
        private MarketDataFeed _marketData;
        private SignalGenerator _signalGenerator;
        private PositionSizer _positionSizer;
        private OrderManager _orderManager;
        private RiskManager _riskManager;

        private BacktestResult _result;
        private decimal _currentEquity;
        private decimal _peakEquity;
        private bool _hasOpenPosition;
        private Position _currentPosition;

        public event EventHandler<string> OnLog;

        public BacktestEngine(
            BacktestConfig config,
            SignalGeneratorConfig signalConfig = null,
            PositionSizerConfig sizerConfig = null,
            OrderManagerConfig orderConfig = null,
            RiskManagerConfig riskConfig = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _signalConfig = signalConfig ?? new SignalGeneratorConfig();
            _sizerConfig = sizerConfig ?? new PositionSizerConfig { TotalCapital = config.InitialCapital };
            _orderConfig = orderConfig ?? new OrderManagerConfig();
            _riskConfig = riskConfig ?? new RiskManagerConfig();
        }

        public BacktestResult Run(IEnumerable<HistoricalOrderBookSnapshot> data)
        {
            Initialize();

            var dataList = data.ToList();
            if (dataList.Count == 0)
            {
                OnLog?.Invoke(this, "No data to backtest");
                return _result;
            }

            _result.StartTime = dataList.First().Timestamp;
            _result.EndTime = dataList.Last().Timestamp;

            OnLog?.Invoke(this, $"Starting backtest with {dataList.Count} snapshots");

            foreach (var snapshot in dataList)
            {
                ProcessSnapshot(snapshot);
            }

            // Close any remaining open position
            if (_hasOpenPosition && _currentPosition != null)
            {
                ClosePosition(_currentPosition, dataList.Last().Timestamp, PositionStatus.ClosedManual);
            }

            FinalizeResults();

            OnLog?.Invoke(this, "Backtest complete");
            return _result;
        }

        private void Initialize()
        {
            _broker = new StubBrokerApi { SimulatedLatencyMs = 0, FillRate = 1.0 };
            _broker.ConnectAsync().Wait();

            _marketData = new MarketDataFeed();
            _marketData.RegisterSymbol(_config.Symbol, _config.TickSize);

            _signalGenerator = new SignalGenerator(_signalConfig);
            _positionSizer = new PositionSizer(_sizerConfig);
            _orderManager = new OrderManager(_broker, _orderConfig);
            _riskManager = new RiskManager(_orderManager, _riskConfig);

            _result = new BacktestResult();
            _currentEquity = _config.InitialCapital;
            _peakEquity = _currentEquity;
            _hasOpenPosition = false;
            _currentPosition = null;

            _result.EquityCurve.Add(_currentEquity);
        }

        private void ProcessSnapshot(HistoricalOrderBookSnapshot snapshot)
        {
            // Build order book from snapshot
            var orderBook = new OrderBook(_config.Symbol, _config.TickSize)
            {
                Timestamp = snapshot.Timestamp,
                SequenceNumber = snapshot.SequenceNumber
            };
            orderBook.UpdateBids(snapshot.Bids);
            orderBook.UpdateAsks(snapshot.Asks);

            // Update broker with current price
            decimal midPrice = orderBook.MidPrice;
            _broker.SetCurrentPrice(_config.Symbol, midPrice);

            // Check existing position
            if (_hasOpenPosition && _currentPosition != null)
            {
                _currentPosition.CurrentPrice = midPrice;

                // Check timeout
                if (snapshot.Timestamp - _currentPosition.EntryTime >= StrategyConstants.MaxHoldingTimeMs)
                {
                    ClosePosition(_currentPosition, snapshot.Timestamp, PositionStatus.ClosedTimeout);
                    return;
                }

                // Check TP/SL
                bool hitTp = _currentPosition.Side == Side.Buy
                    ? midPrice >= _currentPosition.TakeProfitPrice
                    : midPrice <= _currentPosition.TakeProfitPrice;

                bool hitSl = _currentPosition.Side == Side.Buy
                    ? midPrice <= _currentPosition.StopLossPrice
                    : midPrice >= _currentPosition.StopLossPrice;

                if (hitTp)
                {
                    ClosePosition(_currentPosition, snapshot.Timestamp, PositionStatus.ClosedTakeProfit,
                        _currentPosition.TakeProfitPrice);
                    return;
                }

                if (hitSl)
                {
                    ClosePosition(_currentPosition, snapshot.Timestamp, PositionStatus.ClosedStopLoss,
                        _currentPosition.StopLossPrice);
                    return;
                }

                return; // Don't generate new signals while in position
            }

            // Generate signal
            var signal = _signalGenerator.CalculateSignal(orderBook);
            if (!signal.IsValid || !signal.Direction.HasValue)
                return;

            // Calculate position size
            decimal positionSize = _positionSizer.CalculatePositionSize(signal, signal.EntryPrice);
            if (positionSize <= 0)
                return;

            decimal positionValue = positionSize * signal.EntryPrice;

            // Check risk
            if (!_riskManager.CanEnterPosition(signal.Symbol, positionValue, snapshot.Timestamp))
                return;

            // Execute entry
            decimal fillPrice = signal.EntryPrice + (decimal)(_config.SlippageTicks * (double)_config.TickSize *
                (signal.Direction == Side.Buy ? 1 : -1));

            _currentPosition = new Position
            {
                PositionId = $"BT-{snapshot.Timestamp}",
                Symbol = _config.Symbol,
                Side = signal.Direction.Value,
                Quantity = positionSize,
                EntryPrice = fillPrice,
                CurrentPrice = fillPrice,
                TakeProfitPrice = signal.TakeProfitPrice,
                StopLossPrice = signal.StopLossPrice,
                EntryTime = snapshot.Timestamp,
                Status = PositionStatus.Open
            };

            _hasOpenPosition = true;

            OnLog?.Invoke(this, $"[{snapshot.Timestamp}] ENTRY {signal.Direction} {positionSize} @ {fillPrice:F4}, " +
                $"TP={signal.TakeProfitPrice:F4}, SL={signal.StopLossPrice:F4}");
        }

        private void ClosePosition(Position position, long timestamp, PositionStatus status, decimal? exitPrice = null)
        {
            decimal actualExitPrice = exitPrice ?? position.CurrentPrice;

            // Apply slippage on exit
            actualExitPrice += (decimal)(_config.SlippageTicks * (double)_config.TickSize *
                (position.Side == Side.Buy ? -1 : 1));

            position.ExitPrice = actualExitPrice;
            position.ExitTime = timestamp;
            position.Status = status;

            decimal priceDiff = actualExitPrice - position.EntryPrice;
            decimal grossPnL = position.Side == Side.Buy
                ? priceDiff * position.Quantity
                : -priceDiff * position.Quantity;

            decimal commission = position.Quantity * position.EntryPrice * (decimal)_config.CommissionPerTrade * 2; // Entry + exit
            position.RealizedPnL = grossPnL - commission;

            // Update result
            _result.TotalTrades++;
            _result.GrossPnL += grossPnL;
            _result.TotalCommissions += commission;
            _result.TotalPnL += position.RealizedPnL;

            if (position.RealizedPnL > 0)
            {
                _result.WinningTrades++;
            }
            else
            {
                _result.LosingTrades++;
            }

            if (status == PositionStatus.ClosedTimeout)
            {
                _result.TimeoutTrades++;
            }

            _result.AllTrades.Add(position);

            // Update equity curve
            _currentEquity += position.RealizedPnL;
            _result.EquityCurve.Add(_currentEquity);

            // Update peak and drawdown
            if (_currentEquity > _peakEquity)
            {
                _peakEquity = _currentEquity;
            }
            else
            {
                decimal drawdown = _peakEquity - _currentEquity;
                if (drawdown > _result.MaxDrawdown)
                {
                    _result.MaxDrawdown = drawdown;
                    _result.MaxDrawdownPercent = _peakEquity > 0 ? drawdown / _peakEquity : 0;
                    _result.PeakEquity = _peakEquity;
                }
            }

            _hasOpenPosition = false;
            _currentPosition = null;

            OnLog?.Invoke(this, $"[{timestamp}] EXIT {status}: PnL={position.RealizedPnL:+0.00;-0.00}, " +
                $"Hold={(timestamp - position.EntryTime)}ms");
        }

        private void FinalizeResults()
        {
            var trades = _result.AllTrades;
            if (trades.Count == 0) return;

            // Calculate averages
            var winners = trades.Where(t => t.RealizedPnL > 0).ToList();
            var losers = trades.Where(t => t.RealizedPnL <= 0).ToList();

            _result.AvgWin = winners.Count > 0 ? winners.Average(t => t.RealizedPnL) : 0;
            _result.AvgLoss = losers.Count > 0 ? losers.Average(t => t.RealizedPnL) : 0;

            var holdTimes = trades.Select(t => (double)t.HoldingTimeMs).ToList();
            _result.AvgHoldTimeMs = holdTimes.Average();
            _result.MinHoldTimeMs = holdTimes.Min();
            _result.MaxHoldTimeMs = holdTimes.Max();
        }

        // Utility method to generate synthetic test data
        public static List<HistoricalOrderBookSnapshot> GenerateSyntheticData(
            int snapshotCount,
            decimal startPrice,
            decimal tickSize,
            int levelsPerSide,
            long startTimestamp,
            int intervalMs = 100)
        {
            var data = new List<HistoricalOrderBookSnapshot>();
            var random = new Random(42); // Fixed seed for reproducibility
            decimal currentPrice = startPrice;

            for (int i = 0; i < snapshotCount; i++)
            {
                // Random walk for price
                currentPrice += (random.NextDouble() > 0.5 ? 1 : -1) * tickSize * (decimal)(random.NextDouble() * 2);

                var snapshot = new HistoricalOrderBookSnapshot
                {
                    Timestamp = startTimestamp + (i * intervalMs),
                    SequenceNumber = i + 1
                };

                // Generate bid levels
                decimal bidPrice = currentPrice - tickSize;
                for (int j = 0; j < levelsPerSide; j++)
                {
                    decimal quantity = (decimal)(random.NextDouble() * 100 + 10);
                    // Add some imbalance periodically
                    if (i % 20 < 5) quantity *= 2; // More buy pressure
                    if (i % 20 >= 15) quantity *= 0.5m; // Less buy pressure

                    snapshot.Bids.Add(new OrderBookLevel(bidPrice, quantity, random.Next(1, 10)));
                    bidPrice -= tickSize;
                }

                // Generate ask levels
                decimal askPrice = currentPrice + tickSize;
                for (int j = 0; j < levelsPerSide; j++)
                {
                    decimal quantity = (decimal)(random.NextDouble() * 100 + 10);
                    // Inverse imbalance
                    if (i % 20 < 5) quantity *= 0.5m;
                    if (i % 20 >= 15) quantity *= 2;

                    snapshot.Asks.Add(new OrderBookLevel(askPrice, quantity, random.Next(1, 10)));
                    askPrice += tickSize;
                }

                data.Add(snapshot);
            }

            return data;
        }
    }

    #endregion

    #region Program Entry Point

    public class Program
    {
        public static void Main(string[] args)
        {
            Console.WriteLine("HFT Scalping Strategy - Order Book Imbalance");
            Console.WriteLine("============================================\n");

            // Configuration
            var backtestConfig = new BacktestConfig
            {
                Symbol = "BTCUSD",
                TickSize = 0.01m,
                InitialCapital = 100000m,
                CommissionPerTrade = 0.0001,
                SlippageTicks = 0.5
            };

            var signalConfig = new SignalGeneratorConfig
            {
                TopLevels = 5,
                ExtendedLevels = 10,
                ImbalanceThreshold = 0.6,
                RequireDirectionAgreement = true,
                UseExtendedLevels = true
            };

            var sizerConfig = new PositionSizerConfig
            {
                TotalCapital = backtestConfig.InitialCapital,
                BaseCapitalPercentage = 0.02,
                MaxCapitalPercentage = 0.05,
                ScaleWithStrength = true,
                MinPositionSize = 0.01m,
                MaxPositionSize = 10m,
                LotSize = 0.01m
            };

            var orderConfig = new OrderManagerConfig
            {
                UseAggressiveLimitOrders = true,
                MaxHoldingTimeMs = 5000,
                TpTicks = 1,
                SlTicks = 1
            };

            var riskConfig = new RiskManagerConfig
            {
                AllowPyramiding = false,
                MaxConcurrentPositions = 1,
                MaxTradesPerMinute = 60,
                MaxDailyLoss = 5000m,
                CooldownAfterLoss = TimeSpan.FromSeconds(1)
            };

            // Create backtest engine
            var engine = new BacktestEngine(backtestConfig, signalConfig, sizerConfig, orderConfig, riskConfig);
            engine.OnLog += (s, msg) => Console.WriteLine(msg);

            // Generate synthetic data for testing
            Console.WriteLine("Generating synthetic order book data...\n");
            var testData = BacktestEngine.GenerateSyntheticData(
                snapshotCount: 10000,
                startPrice: 50000m,
                tickSize: backtestConfig.TickSize,
                levelsPerSide: 10,
                startTimestamp: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                intervalMs: 100
            );

            // Run backtest
            Console.WriteLine("Running backtest...\n");
            var result = engine.Run(testData);

            // Print results
            Console.WriteLine(result.ToString());

            // Example of live trading setup (not executed)
            Console.WriteLine("\n--- Live Trading Setup Example ---");
            Console.WriteLine("To run live trading, implement IBrokerApi for your broker and use:");
            Console.WriteLine(@"
var broker = new YourBrokerApiImplementation();
var strategy = new StrategyEngine(
    symbol: ""BTCUSD"",
    tickSize: 0.01m,
    broker: broker,
    signalConfig: signalConfig,
    sizerConfig: sizerConfig,
    orderConfig: orderConfig,
    riskConfig: riskConfig
);
strategy.Start();

// Feed market data from your broker's WebSocket connection:
// strategy.ProcessMarketData(orderBookUpdate);
");
        }
    }

    #endregion
}
