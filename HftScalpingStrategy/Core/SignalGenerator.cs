// Signal Generator - Order Book Imbalance Analysis
// Calculates BUY_SIDE_AVG and SELL_SIDE_AVG from top N levels with deterministic formulas

using System;
using System.Collections.Generic;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.Core
{
    /// <summary>
    /// Signal direction
    /// </summary>
    public enum SignalDirection
    {
        None = 0,
        Buy = 1,
        Sell = -1
    }

    /// <summary>
    /// Configuration for signal generation (all formulas are deterministic)
    /// </summary>
    public class SignalConfig
    {
        /// <summary>Number of levels for primary imbalance calculation</summary>
        public int TopLevels { get; set; } = 5;

        /// <summary>Number of levels for extended imbalance calculation</summary>
        public int ExtendedLevels { get; set; } = 10;

        /// <summary>Enable extended (10-level) analysis</summary>
        public bool UseExtendedLevels { get; set; } = true;

        /// <summary>
        /// Require 5-level and 10-level directions to agree for signal validity.
        /// When true, signal is only valid if both top5 and top10 indicate same direction.
        /// </summary>
        public bool RequireDirectionAgreement { get; set; } = false;

        /// <summary>
        /// Imbalance threshold for signal generation.
        /// Signal is generated when imbalance ratio exceeds this threshold.
        /// Range: 0.5 to 1.0 (0.5 = no imbalance required, 1.0 = impossible)
        /// Default: 0.6 (60% on one side triggers signal)
        /// </summary>
        public decimal ImbalanceThreshold { get; set; } = 0.6m;

        /// <summary>
        /// Minimum spread in ticks to generate signal.
        /// Prevents trading when spread is too tight.
        /// </summary>
        public int MinSpreadTicks { get; set; } = 1;

        /// <summary>
        /// Maximum spread in ticks to generate signal.
        /// Prevents trading when spread is too wide.
        /// </summary>
        public int MaxSpreadTicks { get; set; } = 10;

        /// <summary>
        /// Minimum depth required on both sides (in levels)
        /// </summary>
        public int MinDepthLevels { get; set; } = 5;

        /// <summary>
        /// Use volume-weighted average (true) or simple average (false)
        /// </summary>
        public bool UseVolumeWeighting { get; set; } = true;

        /// <summary>
        /// Level decay factor for weighting (closer levels weighted more)
        /// Set to 1.0 for equal weighting, less than 1.0 for decay
        /// </summary>
        public decimal LevelDecayFactor { get; set; } = 1.0m;
    }

    /// <summary>
    /// Computed signal values from order book
    /// All values are deterministic given the same order book state
    /// </summary>
    public class ImbalanceSignal
    {
        // Timestamp and identification
        public long TimestampMs { get; set; }
        public long Sequence { get; set; }
        public string Symbol { get; set; }

        // Market state
        public decimal BestBid { get; set; }
        public decimal BestAsk { get; set; }
        public decimal MidPrice { get; set; }
        public decimal Spread { get; set; }
        public int SpreadTicks { get; set; }

        // Primary imbalance (top N levels, default 5)
        /// <summary>Average quantity on bid side (top N levels)</summary>
        public decimal BuySideAvg { get; set; }

        /// <summary>Average quantity on ask side (top N levels)</summary>
        public decimal SellSideAvg { get; set; }

        /// <summary>Total quantity on bid side (top N levels)</summary>
        public decimal BuySideTotal { get; set; }

        /// <summary>Total quantity on ask side (top N levels)</summary>
        public decimal SellSideTotal { get; set; }

        /// <summary>
        /// Imbalance ratio = BuySideTotal / (BuySideTotal + SellSideTotal)
        /// Range: 0.0 to 1.0
        /// Greater than 0.5 = buy pressure, less than 0.5 = sell pressure
        /// </summary>
        public decimal ImbalanceRatio { get; set; }

        /// <summary>
        /// Imbalance direction from primary analysis
        /// Buy if ratio > threshold, Sell if ratio less than (1 - threshold)
        /// </summary>
        public SignalDirection PrimaryDirection { get; set; }

        /// <summary>
        /// Imbalance strength (how far above threshold)
        /// Range: 0.0 to 1.0 (normalized)
        /// </summary>
        public decimal Strength { get; set; }

        // Extended imbalance (top M levels, default 10)
        /// <summary>Average quantity on bid side (extended levels)</summary>
        public decimal BuySideAvgExtended { get; set; }

        /// <summary>Average quantity on ask side (extended levels)</summary>
        public decimal SellSideAvgExtended { get; set; }

        /// <summary>Total quantity on bid side (extended levels)</summary>
        public decimal BuySideTotalExtended { get; set; }

        /// <summary>Total quantity on ask side (extended levels)</summary>
        public decimal SellSideTotalExtended { get; set; }

        /// <summary>Imbalance ratio for extended levels</summary>
        public decimal ImbalanceRatioExtended { get; set; }

        /// <summary>Direction from extended analysis</summary>
        public SignalDirection ExtendedDirection { get; set; }

        // Signal validity
        /// <summary>Whether primary and extended directions agree</summary>
        public bool DirectionsAgree { get; set; }

        /// <summary>Final signal direction (considering all filters)</summary>
        public SignalDirection Direction { get; set; }

        /// <summary>Whether this signal is valid for trading</summary>
        public bool IsValid { get; set; }

        /// <summary>Reason if signal is invalid</summary>
        public string InvalidReason { get; set; }

        // Entry/exit prices (calculated for +1/-1 tick TP/SL)
        public decimal EntryPrice { get; set; }
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }

        public override string ToString()
        {
            return $"[{TimestampMs}] {Symbol} Dir={Direction} Imb={ImbalanceRatio:P1} " +
                   $"Buy={BuySideAvg:F2} Sell={SellSideAvg:F2} Valid={IsValid}";
        }
    }

    /// <summary>
    /// Generates trading signals from order book imbalance
    /// All calculations are deterministic and reproducible
    /// </summary>
    public class SignalGenerator
    {
        private readonly SignalConfig _config;

        /// <summary>Fired when a valid signal is generated</summary>
        public event EventHandler<ImbalanceSignal> OnSignal;

        public SignalGenerator(SignalConfig config = null)
        {
            _config = config ?? new SignalConfig();
        }

        /// <summary>
        /// Calculate imbalance signal from order book
        /// This is a pure function - same input always produces same output
        /// </summary>
        public ImbalanceSignal Calculate(L2OrderBook book, decimal tickSize)
        {
            var signal = new ImbalanceSignal
            {
                TimestampMs = book.Timestamp,
                Sequence = book.Sequence,
                Symbol = book.Symbol,
                BestBid = book.BestBid,
                BestAsk = book.BestAsk,
                MidPrice = book.MidPrice,
                Spread = book.Spread,
                SpreadTicks = tickSize > 0 ? (int)(book.Spread / tickSize) : 0
            };

            // Validate market conditions
            if (!ValidateMarketConditions(book, signal, tickSize))
            {
                return signal;
            }

            // Get top levels
            var topBids = book.GetTopBids(_config.TopLevels);
            var topAsks = book.GetTopAsks(_config.TopLevels);

            // Calculate primary imbalance (top N levels)
            CalculateSideMetrics(topBids, out signal.BuySideTotal, out signal.BuySideAvg);
            CalculateSideMetrics(topAsks, out signal.SellSideTotal, out signal.SellSideAvg);

            decimal totalVolume = signal.BuySideTotal + signal.SellSideTotal;
            signal.ImbalanceRatio = totalVolume > 0 ? signal.BuySideTotal / totalVolume : 0.5m;

            // Determine primary direction
            signal.PrimaryDirection = DetermineDirection(signal.ImbalanceRatio);
            signal.Strength = CalculateStrength(signal.ImbalanceRatio);

            // Calculate extended imbalance if enabled
            if (_config.UseExtendedLevels)
            {
                var extendedBids = book.GetTopBids(_config.ExtendedLevels);
                var extendedAsks = book.GetTopAsks(_config.ExtendedLevels);

                CalculateSideMetrics(extendedBids, out signal.BuySideTotalExtended, out signal.BuySideAvgExtended);
                CalculateSideMetrics(extendedAsks, out signal.SellSideTotalExtended, out signal.SellSideAvgExtended);

                decimal extendedTotal = signal.BuySideTotalExtended + signal.SellSideTotalExtended;
                signal.ImbalanceRatioExtended = extendedTotal > 0
                    ? signal.BuySideTotalExtended / extendedTotal
                    : 0.5m;

                signal.ExtendedDirection = DetermineDirection(signal.ImbalanceRatioExtended);
                signal.DirectionsAgree = signal.PrimaryDirection == signal.ExtendedDirection ||
                                         signal.PrimaryDirection == SignalDirection.None ||
                                         signal.ExtendedDirection == SignalDirection.None;
            }
            else
            {
                signal.DirectionsAgree = true;
                signal.ExtendedDirection = SignalDirection.None;
            }

            // Determine final signal validity and direction
            DetermineFinalSignal(signal);

            // Calculate entry/exit prices if signal is valid
            if (signal.IsValid && signal.Direction != SignalDirection.None)
            {
                CalculateEntryExitPrices(signal, tickSize);
            }

            // Fire event if valid
            if (signal.IsValid && signal.Direction != SignalDirection.None)
            {
                OnSignal?.Invoke(this, signal);
            }

            return signal;
        }

        private bool ValidateMarketConditions(L2OrderBook book, ImbalanceSignal signal, decimal tickSize)
        {
            // Check depth
            if (book.Bids.Count < _config.MinDepthLevels)
            {
                signal.IsValid = false;
                signal.InvalidReason = $"Insufficient bid depth: {book.Bids.Count} < {_config.MinDepthLevels}";
                return false;
            }

            if (book.Asks.Count < _config.MinDepthLevels)
            {
                signal.IsValid = false;
                signal.InvalidReason = $"Insufficient ask depth: {book.Asks.Count} < {_config.MinDepthLevels}";
                return false;
            }

            // Check spread
            if (signal.SpreadTicks < _config.MinSpreadTicks)
            {
                signal.IsValid = false;
                signal.InvalidReason = $"Spread too tight: {signal.SpreadTicks} < {_config.MinSpreadTicks} ticks";
                return false;
            }

            if (signal.SpreadTicks > _config.MaxSpreadTicks)
            {
                signal.IsValid = false;
                signal.InvalidReason = $"Spread too wide: {signal.SpreadTicks} > {_config.MaxSpreadTicks} ticks";
                return false;
            }

            // Check for crossed book
            if (book.BestBid >= book.BestAsk)
            {
                signal.IsValid = false;
                signal.InvalidReason = $"Crossed book: bid {book.BestBid} >= ask {book.BestAsk}";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Calculate total and average for a side of the book
        /// Formula: Total = sum(quantity[i] * weight[i]) for i in levels
        ///          Average = Total / sum(weight[i])
        /// Weight[i] = LevelDecayFactor ^ i (or 1 if no weighting)
        /// </summary>
        private void CalculateSideMetrics(List<L2Level> levels, out decimal total, out decimal average)
        {
            total = 0;
            average = 0;

            if (levels == null || levels.Count == 0)
                return;

            decimal weightedSum = 0;
            decimal weightSum = 0;

            for (int i = 0; i < levels.Count; i++)
            {
                decimal weight = _config.LevelDecayFactor < 1.0m
                    ? (decimal)Math.Pow((double)_config.LevelDecayFactor, i)
                    : 1.0m;

                decimal quantity = levels[i].Quantity;

                weightedSum += quantity * weight;
                weightSum += weight;
            }

            total = weightedSum;
            average = weightSum > 0 ? weightedSum / weightSum : 0;
        }

        /// <summary>
        /// Determine direction from imbalance ratio
        /// Buy if ratio > threshold, Sell if ratio less than (1 - threshold), None otherwise
        /// </summary>
        private SignalDirection DetermineDirection(decimal imbalanceRatio)
        {
            if (imbalanceRatio > _config.ImbalanceThreshold)
                return SignalDirection.Buy;

            if (imbalanceRatio < (1m - _config.ImbalanceThreshold))
                return SignalDirection.Sell;

            return SignalDirection.None;
        }

        /// <summary>
        /// Calculate signal strength (normalized 0-1)
        /// Strength = how far the ratio is beyond the threshold
        /// </summary>
        private decimal CalculateStrength(decimal imbalanceRatio)
        {
            // Distance from neutral (0.5)
            decimal distanceFromNeutral = Math.Abs(imbalanceRatio - 0.5m);

            // Maximum possible distance is 0.5 (from 0.5 to 0 or 1)
            // Normalize to 0-1 range
            return Math.Min(1.0m, distanceFromNeutral * 2);
        }

        /// <summary>
        /// Determine final signal validity considering all filters
        /// </summary>
        private void DetermineFinalSignal(ImbalanceSignal signal)
        {
            // No direction from primary analysis
            if (signal.PrimaryDirection == SignalDirection.None)
            {
                signal.IsValid = false;
                signal.Direction = SignalDirection.None;
                signal.InvalidReason = "No imbalance detected (ratio within threshold)";
                return;
            }

            // Check direction agreement if required
            if (_config.RequireDirectionAgreement && _config.UseExtendedLevels)
            {
                if (!signal.DirectionsAgree)
                {
                    signal.IsValid = false;
                    signal.Direction = SignalDirection.None;
                    signal.InvalidReason = $"Direction disagreement: top{_config.TopLevels}={signal.PrimaryDirection}, " +
                                          $"top{_config.ExtendedLevels}={signal.ExtendedDirection}";
                    return;
                }
            }

            // Signal is valid
            signal.IsValid = true;
            signal.Direction = signal.PrimaryDirection;
            signal.InvalidReason = null;
        }

        /// <summary>
        /// Calculate entry, TP (+1 tick), and SL (-1 tick) prices
        /// </summary>
        private void CalculateEntryExitPrices(ImbalanceSignal signal, decimal tickSize)
        {
            if (signal.Direction == SignalDirection.Buy)
            {
                // For buy: enter at ask, TP at ask+1tick, SL at ask-1tick
                signal.EntryPrice = signal.BestAsk;
                signal.TakeProfitPrice = signal.BestAsk + tickSize;
                signal.StopLossPrice = signal.BestAsk - tickSize;
            }
            else if (signal.Direction == SignalDirection.Sell)
            {
                // For sell: enter at bid, TP at bid-1tick, SL at bid+1tick
                signal.EntryPrice = signal.BestBid;
                signal.TakeProfitPrice = signal.BestBid - tickSize;
                signal.StopLossPrice = signal.BestBid + tickSize;
            }
        }

        /// <summary>
        /// Get configuration (for logging/debugging)
        /// </summary>
        public SignalConfig GetConfig() => _config;
    }
}
