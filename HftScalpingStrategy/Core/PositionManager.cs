// Position Manager - Tracks positions with hard TP/SL and timeout
// Enforces +1 tick TP, -1 tick SL, 5 second max hold - NO EXCEPTIONS

using System;
using System.Collections.Generic;
using System.Linq;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.Core
{
    /// <summary>
    /// Position side
    /// </summary>
    public enum PositionSide
    {
        Long,
        Short
    }

    /// <summary>
    /// How position was closed
    /// </summary>
    public enum CloseReason
    {
        TakeProfit,
        StopLoss,
        Timeout,
        Manual,
        Signal  // Closed by opposing signal
    }

    /// <summary>
    /// Position state
    /// </summary>
    public enum PositionState
    {
        Open,
        Closed
    }

    /// <summary>
    /// Configuration for position management
    /// </summary>
    public class PositionConfig
    {
        /// <summary>TP distance in ticks (fixed at 1, do not change)</summary>
        public int TakeProfitTicks { get; } = 1;

        /// <summary>SL distance in ticks (fixed at 1, do not change)</summary>
        public int StopLossTicks { get; } = 1;

        /// <summary>Maximum holding time in milliseconds (fixed at 5000, do not change)</summary>
        public int MaxHoldTimeMs { get; } = 5000;

        /// <summary>Allow pyramiding (adding to existing position)</summary>
        public bool AllowPyramiding { get; set; } = false;

        /// <summary>Maximum concurrent positions per symbol</summary>
        public int MaxPositionsPerSymbol { get; set; } = 1;

        /// <summary>Fixed position size (quantity)</summary>
        public decimal FixedPositionSize { get; set; } = 1.0m;

        /// <summary>Use percentage of capital for sizing</summary>
        public bool UsePercentageSizing { get; set; } = false;

        /// <summary>Capital percentage per trade (if UsePercentageSizing)</summary>
        public decimal CapitalPercentage { get; set; } = 0.02m;

        /// <summary>Maximum position size (hard limit)</summary>
        public decimal MaxPositionSize { get; set; } = 100m;

        /// <summary>Minimum position size</summary>
        public decimal MinPositionSize { get; set; } = 0.01m;

        /// <summary>Scale position size with signal strength</summary>
        public bool ScaleWithStrength { get; set; } = false;

        /// <summary>Maximum scaling multiplier when using strength scaling</summary>
        public decimal MaxStrengthMultiplier { get; set; } = 2.0m;
    }

    /// <summary>
    /// Represents a single position
    /// </summary>
    public class Position
    {
        public string Id { get; set; }
        public string Symbol { get; set; }
        public PositionSide Side { get; set; }
        public PositionState State { get; set; }

        // Entry details
        public decimal Quantity { get; set; }
        public decimal EntryPrice { get; set; }
        public long EntryTimestampMs { get; set; }
        public long EntrySequence { get; set; }

        // Exit levels (fixed at entry)
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }
        public long TimeoutTimestampMs { get; set; }

        // Exit details (filled when closed)
        public decimal? ExitPrice { get; set; }
        public long? ExitTimestampMs { get; set; }
        public long? ExitSequence { get; set; }
        public CloseReason? CloseReason { get; set; }

        // PnL
        public decimal RealizedPnL { get; set; }
        public decimal UnrealizedPnL { get; set; }

        // Signal info at entry
        public decimal ImbalanceRatio { get; set; }
        public decimal SignalStrength { get; set; }

        // Computed properties
        public long HoldTimeMs => State == PositionState.Closed && ExitTimestampMs.HasValue
            ? ExitTimestampMs.Value - EntryTimestampMs
            : 0;

        public bool IsTimedOut(long currentTimestampMs) =>
            currentTimestampMs >= TimeoutTimestampMs;

        public bool HitTakeProfit(decimal currentPrice) =>
            Side == PositionSide.Long
                ? currentPrice >= TakeProfitPrice
                : currentPrice <= TakeProfitPrice;

        public bool HitStopLoss(decimal currentPrice) =>
            Side == PositionSide.Long
                ? currentPrice <= StopLossPrice
                : currentPrice >= StopLossPrice;

        public void UpdateUnrealizedPnL(decimal currentPrice)
        {
            if (State != PositionState.Open) return;

            decimal priceDiff = currentPrice - EntryPrice;
            UnrealizedPnL = Side == PositionSide.Long
                ? priceDiff * Quantity
                : -priceDiff * Quantity;
        }

        public override string ToString()
        {
            return $"[{Id}] {Symbol} {Side} {Quantity}@{EntryPrice:F4} " +
                   $"TP={TakeProfitPrice:F4} SL={StopLossPrice:F4} " +
                   $"State={State} PnL={RealizedPnL:+0.00;-0.00}";
        }
    }

    /// <summary>
    /// Trade result for logging and analysis
    /// </summary>
    public class TradeResult
    {
        public Position Position { get; set; }
        public bool IsWin => Position.RealizedPnL > 0;
        public bool IsLoss => Position.RealizedPnL < 0;
        public bool IsBreakeven => Position.RealizedPnL == 0;

        public override string ToString()
        {
            var p = Position;
            return $"{p.EntryTimestampMs},{p.Symbol},{p.Side},{p.Quantity:F4}," +
                   $"{p.EntryPrice:F8},{p.ExitPrice:F8},{p.RealizedPnL:F8}," +
                   $"{p.HoldTimeMs},{p.CloseReason},{p.ImbalanceRatio:F4},{p.SignalStrength:F4}";
        }

        public static string CsvHeader =>
            "entry_ts,symbol,side,qty,entry_px,exit_px,pnl,hold_ms,close_reason,imbalance,strength";
    }

    /// <summary>
    /// Event args for position events
    /// </summary>
    public class PositionEventArgs : EventArgs
    {
        public Position Position { get; }
        public PositionEventArgs(Position position) => Position = position;
    }

    /// <summary>
    /// Manages positions with hard TP/SL/timeout enforcement
    /// </summary>
    public class PositionManager
    {
        private readonly PositionConfig _config;
        private readonly Dictionary<string, Position> _positions = new Dictionary<string, Position>();
        private readonly List<TradeResult> _tradeHistory = new List<TradeResult>();
        private readonly object _lock = new object();
        private int _positionIdCounter;

        /// <summary>Current capital for position sizing</summary>
        public decimal Capital { get; set; } = 100000m;

        /// <summary>Fired when position is opened</summary>
        public event EventHandler<PositionEventArgs> OnPositionOpened;

        /// <summary>Fired when position is closed</summary>
        public event EventHandler<PositionEventArgs> OnPositionClosed;

        public PositionManager(PositionConfig config = null)
        {
            _config = config ?? new PositionConfig();
        }

        /// <summary>
        /// Check if we can open a new position
        /// </summary>
        public bool CanOpenPosition(string symbol)
        {
            lock (_lock)
            {
                if (!_config.AllowPyramiding)
                {
                    var existing = _positions.Values
                        .Where(p => p.Symbol == symbol && p.State == PositionState.Open)
                        .ToList();

                    if (existing.Count >= _config.MaxPositionsPerSymbol)
                        return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Calculate position size based on config
        /// </summary>
        public decimal CalculatePositionSize(ImbalanceSignal signal)
        {
            decimal size = _config.FixedPositionSize;

            if (_config.UsePercentageSizing && signal.EntryPrice > 0)
            {
                decimal positionValue = Capital * _config.CapitalPercentage;
                size = positionValue / signal.EntryPrice;
            }

            // Scale with strength if enabled
            if (_config.ScaleWithStrength)
            {
                decimal multiplier = 1m + (signal.Strength * (_config.MaxStrengthMultiplier - 1m));
                size *= multiplier;
            }

            // Apply limits
            size = Math.Max(_config.MinPositionSize, size);
            size = Math.Min(_config.MaxPositionSize, size);

            return Math.Round(size, 8);
        }

        /// <summary>
        /// Open a new position
        /// </summary>
        public Position OpenPosition(ImbalanceSignal signal, decimal tickSize, decimal? overrideSize = null)
        {
            lock (_lock)
            {
                if (!CanOpenPosition(signal.Symbol))
                    return null;

                decimal quantity = overrideSize ?? CalculatePositionSize(signal);
                if (quantity <= 0)
                    return null;

                var side = signal.Direction == SignalDirection.Buy
                    ? PositionSide.Long
                    : PositionSide.Short;

                var position = new Position
                {
                    Id = $"POS-{++_positionIdCounter:D6}",
                    Symbol = signal.Symbol,
                    Side = side,
                    State = PositionState.Open,
                    Quantity = quantity,
                    EntryPrice = signal.EntryPrice,
                    EntryTimestampMs = signal.TimestampMs,
                    EntrySequence = signal.Sequence,
                    TakeProfitPrice = signal.TakeProfitPrice,
                    StopLossPrice = signal.StopLossPrice,
                    TimeoutTimestampMs = signal.TimestampMs + _config.MaxHoldTimeMs,
                    ImbalanceRatio = signal.ImbalanceRatio,
                    SignalStrength = signal.Strength
                };

                _positions[position.Id] = position;
                OnPositionOpened?.Invoke(this, new PositionEventArgs(position));

                return position;
            }
        }

        /// <summary>
        /// Update positions with current market data
        /// Checks TP/SL/timeout and closes positions as needed
        /// </summary>
        public List<Position> UpdatePositions(L2OrderBook book, long currentTimestampMs)
        {
            var closedPositions = new List<Position>();

            lock (_lock)
            {
                var openPositions = _positions.Values
                    .Where(p => p.Symbol == book.Symbol && p.State == PositionState.Open)
                    .ToList();

                foreach (var position in openPositions)
                {
                    // Get current price based on position side
                    // For long: exit at bid (sell), For short: exit at ask (buy)
                    decimal currentPrice = position.Side == PositionSide.Long
                        ? book.BestBid
                        : book.BestAsk;

                    // Update unrealized PnL
                    position.UpdateUnrealizedPnL(currentPrice);

                    // Check timeout FIRST (hard stop - no exceptions)
                    if (position.IsTimedOut(currentTimestampMs))
                    {
                        ClosePosition(position, currentPrice, currentTimestampMs, book.Sequence, CloseReason.Timeout);
                        closedPositions.Add(position);
                        continue;
                    }

                    // Check take profit
                    if (position.HitTakeProfit(currentPrice))
                    {
                        // Close at TP price exactly
                        ClosePosition(position, position.TakeProfitPrice, currentTimestampMs, book.Sequence, CloseReason.TakeProfit);
                        closedPositions.Add(position);
                        continue;
                    }

                    // Check stop loss
                    if (position.HitStopLoss(currentPrice))
                    {
                        // Close at SL price exactly
                        ClosePosition(position, position.StopLossPrice, currentTimestampMs, book.Sequence, CloseReason.StopLoss);
                        closedPositions.Add(position);
                        continue;
                    }
                }
            }

            return closedPositions;
        }

        /// <summary>
        /// Force close a position
        /// </summary>
        public void ClosePosition(Position position, decimal exitPrice, long exitTimestampMs,
            long exitSequence, CloseReason reason)
        {
            lock (_lock)
            {
                if (position.State != PositionState.Open)
                    return;

                position.State = PositionState.Closed;
                position.ExitPrice = exitPrice;
                position.ExitTimestampMs = exitTimestampMs;
                position.ExitSequence = exitSequence;
                position.CloseReason = reason;

                // Calculate realized PnL
                decimal priceDiff = exitPrice - position.EntryPrice;
                position.RealizedPnL = position.Side == PositionSide.Long
                    ? priceDiff * position.Quantity
                    : -priceDiff * position.Quantity;

                position.UnrealizedPnL = 0;

                // Update capital
                Capital += position.RealizedPnL;

                // Record trade
                _tradeHistory.Add(new TradeResult { Position = position });

                OnPositionClosed?.Invoke(this, new PositionEventArgs(position));
            }
        }

        /// <summary>
        /// Get all open positions
        /// </summary>
        public List<Position> GetOpenPositions(string symbol = null)
        {
            lock (_lock)
            {
                return _positions.Values
                    .Where(p => p.State == PositionState.Open)
                    .Where(p => symbol == null || p.Symbol == symbol)
                    .ToList();
            }
        }

        /// <summary>
        /// Get trade history
        /// </summary>
        public List<TradeResult> GetTradeHistory() => _tradeHistory.ToList();

        /// <summary>
        /// Check if there's an open position for symbol
        /// </summary>
        public bool HasOpenPosition(string symbol)
        {
            lock (_lock)
            {
                return _positions.Values.Any(p => p.Symbol == symbol && p.State == PositionState.Open);
            }
        }

        /// <summary>
        /// Get current open position for symbol (if any)
        /// </summary>
        public Position GetOpenPosition(string symbol)
        {
            lock (_lock)
            {
                return _positions.Values
                    .FirstOrDefault(p => p.Symbol == symbol && p.State == PositionState.Open);
            }
        }

        /// <summary>
        /// Reset all positions and history
        /// </summary>
        public void Reset()
        {
            lock (_lock)
            {
                _positions.Clear();
                _tradeHistory.Clear();
                _positionIdCounter = 0;
            }
        }

        /// <summary>
        /// Get statistics
        /// </summary>
        public PositionStats GetStats()
        {
            lock (_lock)
            {
                var trades = _tradeHistory;
                var stats = new PositionStats
                {
                    TotalTrades = trades.Count,
                    OpenPositions = _positions.Values.Count(p => p.State == PositionState.Open)
                };

                if (trades.Count == 0)
                    return stats;

                stats.Winners = trades.Count(t => t.IsWin);
                stats.Losers = trades.Count(t => t.IsLoss);
                stats.Breakeven = trades.Count(t => t.IsBreakeven);
                stats.WinRate = (decimal)stats.Winners / trades.Count;

                stats.TotalPnL = trades.Sum(t => t.Position.RealizedPnL);
                stats.AvgPnL = stats.TotalPnL / trades.Count;

                var wins = trades.Where(t => t.IsWin).Select(t => t.Position.RealizedPnL).ToList();
                var losses = trades.Where(t => t.IsLoss).Select(t => t.Position.RealizedPnL).ToList();

                stats.AvgWin = wins.Count > 0 ? wins.Average() : 0;
                stats.AvgLoss = losses.Count > 0 ? losses.Average() : 0;

                stats.AvgHoldTimeMs = trades.Average(t => t.Position.HoldTimeMs);
                stats.MinHoldTimeMs = trades.Min(t => t.Position.HoldTimeMs);
                stats.MaxHoldTimeMs = trades.Max(t => t.Position.HoldTimeMs);

                stats.TakeProfitCount = trades.Count(t => t.Position.CloseReason == CloseReason.TakeProfit);
                stats.StopLossCount = trades.Count(t => t.Position.CloseReason == CloseReason.StopLoss);
                stats.TimeoutCount = trades.Count(t => t.Position.CloseReason == CloseReason.Timeout);

                // Calculate max drawdown
                decimal peak = Capital;
                decimal maxDrawdown = 0;
                decimal runningCapital = Capital - stats.TotalPnL; // Start from beginning

                foreach (var trade in trades)
                {
                    runningCapital += trade.Position.RealizedPnL;
                    if (runningCapital > peak)
                        peak = runningCapital;
                    else
                    {
                        decimal drawdown = peak - runningCapital;
                        if (drawdown > maxDrawdown)
                            maxDrawdown = drawdown;
                    }
                }
                stats.MaxDrawdown = maxDrawdown;

                return stats;
            }
        }
    }

    /// <summary>
    /// Position statistics
    /// </summary>
    public class PositionStats
    {
        public int TotalTrades { get; set; }
        public int OpenPositions { get; set; }
        public int Winners { get; set; }
        public int Losers { get; set; }
        public int Breakeven { get; set; }
        public decimal WinRate { get; set; }

        public decimal TotalPnL { get; set; }
        public decimal AvgPnL { get; set; }
        public decimal AvgWin { get; set; }
        public decimal AvgLoss { get; set; }
        public decimal MaxDrawdown { get; set; }

        public double AvgHoldTimeMs { get; set; }
        public long MinHoldTimeMs { get; set; }
        public long MaxHoldTimeMs { get; set; }

        public int TakeProfitCount { get; set; }
        public int StopLossCount { get; set; }
        public int TimeoutCount { get; set; }

        public decimal ProfitFactor => AvgLoss != 0 && Losers > 0
            ? Math.Abs((AvgWin * Winners) / (AvgLoss * Losers))
            : 0;

        public decimal ExpectedValue => TotalTrades > 0 ? TotalPnL / TotalTrades : 0;

        public override string ToString()
        {
            return $"Trades: {TotalTrades} | Win: {WinRate:P1} | " +
                   $"PnL: {TotalPnL:+0.00;-0.00} | EV: {ExpectedValue:+0.0000;-0.0000} | " +
                   $"TP:{TakeProfitCount} SL:{StopLossCount} TO:{TimeoutCount}";
        }
    }
}
