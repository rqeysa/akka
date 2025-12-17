// Broker Interface - Stub for future integration
// This interface defines the contract for broker connectivity
// Implementation will be provided later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HftScalpingStrategy.Core
{
    /// <summary>
    /// Order type
    /// </summary>
    public enum OrderType
    {
        Market,
        Limit,
        AggressiveLimit  // Limit order priced to take liquidity
    }

    /// <summary>
    /// Order status
    /// </summary>
    public enum OrderStatus
    {
        Pending,
        Submitted,
        Acknowledged,
        PartiallyFilled,
        Filled,
        Cancelled,
        Rejected,
        Expired
    }

    /// <summary>
    /// Order request
    /// </summary>
    public class OrderRequest
    {
        public string ClientOrderId { get; set; }
        public string Symbol { get; set; }
        public SignalDirection Side { get; set; }
        public OrderType Type { get; set; }
        public decimal Quantity { get; set; }
        public decimal? Price { get; set; }  // Required for limit orders
        public long TimestampMs { get; set; }

        // Bracket order support
        public decimal? TakeProfitPrice { get; set; }
        public decimal? StopLossPrice { get; set; }
        public int? TimeoutMs { get; set; }
    }

    /// <summary>
    /// Order response / execution report
    /// </summary>
    public class OrderResponse
    {
        public string OrderId { get; set; }  // Exchange order ID
        public string ClientOrderId { get; set; }
        public string Symbol { get; set; }
        public SignalDirection Side { get; set; }
        public OrderType Type { get; set; }
        public OrderStatus Status { get; set; }

        public decimal RequestedQuantity { get; set; }
        public decimal FilledQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal AveragePrice { get; set; }
        public decimal? LastFillPrice { get; set; }
        public decimal? LastFillQuantity { get; set; }

        public long SubmitTimestampMs { get; set; }
        public long? AckTimestampMs { get; set; }
        public long? FillTimestampMs { get; set; }
        public long? CompleteTimestampMs { get; set; }

        public string RejectReason { get; set; }
        public string ExchangeMessage { get; set; }

        // Latency metrics
        public long? SubmitToAckLatencyUs { get; set; }
        public long? SubmitToFillLatencyUs { get; set; }
    }

    /// <summary>
    /// Account balance and status
    /// </summary>
    public class AccountInfo
    {
        public decimal Balance { get; set; }
        public decimal AvailableBalance { get; set; }
        public decimal MarginUsed { get; set; }
        public decimal UnrealizedPnL { get; set; }
        public decimal RealizedPnL { get; set; }
        public bool IsConnected { get; set; }
        public long LastUpdateMs { get; set; }
    }

    /// <summary>
    /// Event args for order updates
    /// </summary>
    public class OrderUpdateEventArgs : EventArgs
    {
        public OrderResponse Order { get; }
        public OrderUpdateEventArgs(OrderResponse order) => Order = order;
    }

    /// <summary>
    /// Interface for broker API integration
    /// Implementations should handle:
    /// - Connection management
    /// - Order submission and management
    /// - Position queries
    /// - Account information
    /// </summary>
    public interface IBrokerApi
    {
        /// <summary>Is connected to broker</summary>
        bool IsConnected { get; }

        /// <summary>Connect to broker</summary>
        Task<bool> ConnectAsync();

        /// <summary>Disconnect from broker</summary>
        Task DisconnectAsync();

        /// <summary>Submit new order</summary>
        Task<OrderResponse> SubmitOrderAsync(OrderRequest request);

        /// <summary>Cancel order</summary>
        Task<bool> CancelOrderAsync(string orderId);

        /// <summary>Modify order price/quantity</summary>
        Task<OrderResponse> ModifyOrderAsync(string orderId, decimal? newPrice, decimal? newQuantity);

        /// <summary>Get order status</summary>
        Task<OrderResponse> GetOrderAsync(string orderId);

        /// <summary>Get all open orders</summary>
        Task<List<OrderResponse>> GetOpenOrdersAsync(string symbol = null);

        /// <summary>Get account info</summary>
        Task<AccountInfo> GetAccountInfoAsync();

        /// <summary>Order update event</summary>
        event EventHandler<OrderUpdateEventArgs> OnOrderUpdate;

        /// <summary>Connection status event</summary>
        event EventHandler<bool> OnConnectionStatus;

        /// <summary>Error event</summary>
        event EventHandler<string> OnError;
    }

    /// <summary>
    /// Stub implementation for backtesting and development
    /// Simulates order execution with configurable latency and fill rates
    /// </summary>
    public class StubBrokerApi : IBrokerApi
    {
        private bool _isConnected;
        private readonly Dictionary<string, OrderResponse> _orders = new Dictionary<string, OrderResponse>();
        private int _orderIdCounter;
        private readonly object _lock = new object();
        private readonly Random _random = new Random();

        /// <summary>Simulated latency in microseconds</summary>
        public int SimulatedLatencyUs { get; set; } = 100;

        /// <summary>Fill probability (1.0 = always fill)</summary>
        public double FillProbability { get; set; } = 1.0;

        /// <summary>Reject probability (for testing rejection handling)</summary>
        public double RejectProbability { get; set; } = 0.0;

        /// <summary>Slippage in ticks (for market orders)</summary>
        public int SlippageTicks { get; set; } = 0;

        /// <summary>Current simulated prices by symbol</summary>
        public Dictionary<string, (decimal Bid, decimal Ask)> CurrentPrices { get; } =
            new Dictionary<string, (decimal Bid, decimal Ask)>();

        public bool IsConnected => _isConnected;

        public event EventHandler<OrderUpdateEventArgs> OnOrderUpdate;
        public event EventHandler<bool> OnConnectionStatus;
        public event EventHandler<string> OnError;

        public Task<bool> ConnectAsync()
        {
            _isConnected = true;
            OnConnectionStatus?.Invoke(this, true);
            return Task.FromResult(true);
        }

        public Task DisconnectAsync()
        {
            _isConnected = false;
            OnConnectionStatus?.Invoke(this, false);
            return Task.CompletedTask;
        }

        public Task<OrderResponse> SubmitOrderAsync(OrderRequest request)
        {
            lock (_lock)
            {
                var response = new OrderResponse
                {
                    OrderId = $"STUB-{++_orderIdCounter:D8}",
                    ClientOrderId = request.ClientOrderId,
                    Symbol = request.Symbol,
                    Side = request.Side,
                    Type = request.Type,
                    RequestedQuantity = request.Quantity,
                    SubmitTimestampMs = request.TimestampMs
                };

                // Simulate rejection
                if (_random.NextDouble() < RejectProbability)
                {
                    response.Status = OrderStatus.Rejected;
                    response.RejectReason = "Simulated rejection";
                    response.CompleteTimestampMs = request.TimestampMs;
                    _orders[response.OrderId] = response;
                    OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(response));
                    return Task.FromResult(response);
                }

                // Simulate acknowledgment
                response.Status = OrderStatus.Acknowledged;
                response.AckTimestampMs = request.TimestampMs;
                response.SubmitToAckLatencyUs = SimulatedLatencyUs;

                // Simulate fill
                if (_random.NextDouble() < FillProbability)
                {
                    response.Status = OrderStatus.Filled;
                    response.FilledQuantity = request.Quantity;
                    response.RemainingQuantity = 0;
                    response.FillTimestampMs = request.TimestampMs;
                    response.CompleteTimestampMs = request.TimestampMs;
                    response.SubmitToFillLatencyUs = SimulatedLatencyUs;

                    // Determine fill price
                    if (CurrentPrices.TryGetValue(request.Symbol, out var prices))
                    {
                        decimal basePrice = request.Side == SignalDirection.Buy ? prices.Ask : prices.Bid;
                        response.AveragePrice = basePrice;
                        response.LastFillPrice = basePrice;
                        response.LastFillQuantity = request.Quantity;
                    }
                    else if (request.Price.HasValue)
                    {
                        response.AveragePrice = request.Price.Value;
                        response.LastFillPrice = request.Price.Value;
                        response.LastFillQuantity = request.Quantity;
                    }
                }
                else
                {
                    response.Status = OrderStatus.Pending;
                    response.RemainingQuantity = request.Quantity;
                }

                _orders[response.OrderId] = response;
                OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(response));

                return Task.FromResult(response);
            }
        }

        public Task<bool> CancelOrderAsync(string orderId)
        {
            lock (_lock)
            {
                if (_orders.TryGetValue(orderId, out var order))
                {
                    if (order.Status == OrderStatus.Pending || order.Status == OrderStatus.Acknowledged)
                    {
                        order.Status = OrderStatus.Cancelled;
                        order.CompleteTimestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        OnOrderUpdate?.Invoke(this, new OrderUpdateEventArgs(order));
                        return Task.FromResult(true);
                    }
                }
                return Task.FromResult(false);
            }
        }

        public Task<OrderResponse> ModifyOrderAsync(string orderId, decimal? newPrice, decimal? newQuantity)
        {
            lock (_lock)
            {
                if (_orders.TryGetValue(orderId, out var order))
                {
                    // In stub, we don't actually modify - just return current state
                    return Task.FromResult(order);
                }
                return Task.FromResult<OrderResponse>(null);
            }
        }

        public Task<OrderResponse> GetOrderAsync(string orderId)
        {
            lock (_lock)
            {
                _orders.TryGetValue(orderId, out var order);
                return Task.FromResult(order);
            }
        }

        public Task<List<OrderResponse>> GetOpenOrdersAsync(string symbol = null)
        {
            lock (_lock)
            {
                var openOrders = _orders.Values
                    .Where(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Acknowledged)
                    .Where(o => symbol == null || o.Symbol == symbol)
                    .ToList();
                return Task.FromResult(openOrders);
            }
        }

        public Task<AccountInfo> GetAccountInfoAsync()
        {
            return Task.FromResult(new AccountInfo
            {
                Balance = 100000m,
                AvailableBalance = 100000m,
                IsConnected = _isConnected,
                LastUpdateMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }

        /// <summary>
        /// Set current prices for a symbol (for simulation)
        /// </summary>
        public void SetPrices(string symbol, decimal bid, decimal ask)
        {
            CurrentPrices[symbol] = (bid, ask);
        }
    }
}
