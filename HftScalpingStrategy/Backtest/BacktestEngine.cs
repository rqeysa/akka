// Backtest Engine - Replays historical L2 data with full logging
// Deterministic execution with comprehensive metrics output

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HftScalpingStrategy.Core;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.Backtest
{
    /// <summary>
    /// Configuration for backtest
    /// </summary>
    public class BacktestConfig
    {
        public string Symbol { get; set; } = "BTCUSD";
        public decimal TickSize { get; set; } = 0.01m;
        public decimal InitialCapital { get; set; } = 100000m;

        // Cost model
        public decimal CommissionPerTrade { get; set; } = 0m;  // Flat fee per trade
        public decimal CommissionRate { get; set; } = 0.0001m; // 1 bp
        public decimal SlippageTicks { get; set; } = 0m;

        // Output
        public string OutputDirectory { get; set; } = "./backtest_output";
        public bool WriteTradeLog { get; set; } = true;
        public bool WriteSignalLog { get; set; } = true;
        public bool WriteEquityCurve { get; set; } = true;
        public bool Verbose { get; set; } = false;
    }

    /// <summary>
    /// Signal log entry
    /// </summary>
    public class SignalLogEntry
    {
        public long TimestampMs { get; set; }
        public long Sequence { get; set; }
        public decimal BestBid { get; set; }
        public decimal BestAsk { get; set; }
        public decimal BuySideAvg5 { get; set; }
        public decimal SellSideAvg5 { get; set; }
        public decimal ImbalanceRatio5 { get; set; }
        public decimal BuySideAvg10 { get; set; }
        public decimal SellSideAvg10 { get; set; }
        public decimal ImbalanceRatio10 { get; set; }
        public SignalDirection Direction5 { get; set; }
        public SignalDirection Direction10 { get; set; }
        public bool DirectionsAgree { get; set; }
        public SignalDirection FinalDirection { get; set; }
        public decimal Strength { get; set; }
        public bool IsValid { get; set; }
        public string InvalidReason { get; set; }
        public bool PositionTaken { get; set; }
        public string PositionId { get; set; }

        public static string CsvHeader =>
            "timestamp_ms,sequence,best_bid,best_ask,buy_avg5,sell_avg5,imbalance5," +
            "buy_avg10,sell_avg10,imbalance10,dir5,dir10,agree,final_dir,strength,valid,reason,pos_taken,pos_id";

        public string ToCsv()
        {
            return $"{TimestampMs},{Sequence},{BestBid:F8},{BestAsk:F8}," +
                   $"{BuySideAvg5:F4},{SellSideAvg5:F4},{ImbalanceRatio5:F6}," +
                   $"{BuySideAvg10:F4},{SellSideAvg10:F4},{ImbalanceRatio10:F6}," +
                   $"{(int)Direction5},{(int)Direction10},{(DirectionsAgree ? 1 : 0)}," +
                   $"{(int)FinalDirection},{Strength:F4},{(IsValid ? 1 : 0)}," +
                   $"\"{InvalidReason ?? ""}\",{(PositionTaken ? 1 : 0)},{PositionId ?? ""}";
        }
    }

    /// <summary>
    /// Equity curve point
    /// </summary>
    public class EquityPoint
    {
        public long TimestampMs { get; set; }
        public int TradeNumber { get; set; }
        public decimal Equity { get; set; }
        public decimal Drawdown { get; set; }
        public decimal DrawdownPercent { get; set; }

        public static string CsvHeader => "timestamp_ms,trade_num,equity,drawdown,drawdown_pct";

        public string ToCsv() =>
            $"{TimestampMs},{TradeNumber},{Equity:F4},{Drawdown:F4},{DrawdownPercent:F6}";
    }

    /// <summary>
    /// Comprehensive backtest results
    /// </summary>
    public class BacktestResult
    {
        // Run info
        public string RunId { get; set; }
        public DateTime RunTime { get; set; }
        public string DataFile { get; set; }
        public BacktestConfig Config { get; set; }
        public SignalConfig SignalConfig { get; set; }
        public PositionConfig PositionConfig { get; set; }

        // Data summary
        public int TotalEvents { get; set; }
        public int SnapshotEvents { get; set; }
        public int DeltaEvents { get; set; }
        public int SequenceGaps { get; set; }
        public long DataStartMs { get; set; }
        public long DataEndMs { get; set; }
        public TimeSpan DataDuration => TimeSpan.FromMilliseconds(DataEndMs - DataStartMs);

        // Signal summary
        public int TotalSignalsEvaluated { get; set; }
        public int ValidSignals { get; set; }
        public int BuySignals { get; set; }
        public int SellSignals { get; set; }
        public int FilteredByAgreement { get; set; }
        public int FilteredBySpread { get; set; }
        public int FilteredByDepth { get; set; }

        // Trade summary
        public int TotalTrades { get; set; }
        public int Winners { get; set; }
        public int Losers { get; set; }
        public int Breakeven { get; set; }
        public decimal WinRate { get; set; }

        // PnL
        public decimal GrossPnL { get; set; }
        public decimal TotalCommissions { get; set; }
        public decimal NetPnL { get; set; }
        public decimal AvgPnLPerTrade { get; set; }
        public decimal AvgWin { get; set; }
        public decimal AvgLoss { get; set; }
        public decimal ProfitFactor { get; set; }
        public decimal ExpectedValue { get; set; }

        // Risk
        public decimal MaxDrawdown { get; set; }
        public decimal MaxDrawdownPercent { get; set; }
        public decimal SharpeProxy { get; set; }  // Simplified Sharpe calculation

        // Hold times
        public double AvgHoldTimeMs { get; set; }
        public long MinHoldTimeMs { get; set; }
        public long MaxHoldTimeMs { get; set; }

        // Exit reasons
        public int TakeProfitExits { get; set; }
        public int StopLossExits { get; set; }
        public int TimeoutExits { get; set; }

        // Equity curve
        public List<EquityPoint> EquityCurve { get; set; } = new List<EquityPoint>();

        // Trade log
        public List<TradeResult> Trades { get; set; } = new List<TradeResult>();

        // Signal log (if enabled)
        public List<SignalLogEntry> SignalLog { get; set; } = new List<SignalLogEntry>();

        // Processing stats
        public long WallClockMs { get; set; }
        public double EventsPerSecond { get; set; }

        public string GetSummary()
        {
            var sb = new StringBuilder();
            sb.AppendLine("╔════════════════════════════════════════════════════════════════╗");
            sb.AppendLine("║                     BACKTEST RESULTS                           ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine($"║ Run ID: {RunId,-54} ║");
            sb.AppendLine($"║ Data: {DataFile,-56} ║");
            sb.AppendLine($"║ Duration: {DataDuration.TotalMinutes:F1} minutes ({TotalEvents:N0} events)                       ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ SIGNALS                                                        ║");
            sb.AppendLine($"║   Evaluated: {TotalSignalsEvaluated,10:N0}  Valid: {ValidSignals,10:N0}              ║");
            sb.AppendLine($"║   Buy: {BuySignals,10:N0}       Sell: {SellSignals,10:N0}                   ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ TRADES                                                         ║");
            sb.AppendLine($"║   Total: {TotalTrades,10:N0}                                            ║");
            sb.AppendLine($"║   Winners: {Winners,8:N0}   Losers: {Losers,8:N0}   BE: {Breakeven,8:N0}        ║");
            sb.AppendLine($"║   Win Rate: {WinRate,8:P1}                                          ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ P&L                                                            ║");
            sb.AppendLine($"║   Gross: {GrossPnL,12:+0.00;-0.00}    Commissions: {TotalCommissions,12:F2}       ║");
            sb.AppendLine($"║   Net:   {NetPnL,12:+0.00;-0.00}                                       ║");
            sb.AppendLine($"║   Avg/Trade: {AvgPnLPerTrade,10:+0.0000;-0.0000}    EV: {ExpectedValue,10:+0.0000;-0.0000}          ║");
            sb.AppendLine($"║   Avg Win:   {AvgWin,10:+0.0000;-0.0000}    Avg Loss: {AvgLoss,10:+0.0000;-0.0000}  ║");
            sb.AppendLine($"║   Profit Factor: {ProfitFactor,8:F2}                                   ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ RISK                                                           ║");
            sb.AppendLine($"║   Max Drawdown: {MaxDrawdown,10:F2} ({MaxDrawdownPercent:P2})                  ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ HOLD TIMES (ms)                                                ║");
            sb.AppendLine($"║   Avg: {AvgHoldTimeMs,8:F0}    Min: {MinHoldTimeMs,8}    Max: {MaxHoldTimeMs,8}     ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ EXIT REASONS                                                   ║");
            sb.AppendLine($"║   TP: {TakeProfitExits,8:N0}    SL: {StopLossExits,8:N0}    Timeout: {TimeoutExits,8:N0}   ║");
            sb.AppendLine("╠════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║ PERFORMANCE                                                    ║");
            sb.AppendLine($"║   Wall Clock: {WallClockMs:N0} ms    Rate: {EventsPerSecond:N0} events/sec        ║");
            sb.AppendLine("╚════════════════════════════════════════════════════════════════╝");
            return sb.ToString();
        }
    }

    /// <summary>
    /// Backtest engine that replays L2 data deterministically
    /// </summary>
    public class BacktestEngine
    {
        private readonly BacktestConfig _config;
        private readonly SignalConfig _signalConfig;
        private readonly PositionConfig _positionConfig;

        private SignalGenerator _signalGenerator;
        private PositionManager _positionManager;
        private L2OrderBook _orderBook;
        private BacktestResult _result;

        private decimal _equity;
        private decimal _peakEquity;
        private int _signalCount;

        public event EventHandler<string> OnLog;

        public BacktestEngine(
            BacktestConfig config = null,
            SignalConfig signalConfig = null,
            PositionConfig positionConfig = null)
        {
            _config = config ?? new BacktestConfig();
            _signalConfig = signalConfig ?? new SignalConfig();
            _positionConfig = positionConfig ?? new PositionConfig();
        }

        /// <summary>
        /// Run backtest on historical data file
        /// </summary>
        public BacktestResult Run(string dataFilePath, L2LoadOptions loadOptions = null)
        {
            var startTime = DateTime.UtcNow;

            // Load data
            Log($"Loading data from {dataFilePath}...");
            var (records, loadStats) = L2DataLoader.LoadFileWithStats(dataFilePath, loadOptions);
            Log($"Loaded {records.Count:N0} records");
            Log(loadStats.ToString());

            // Convert to events
            var events = L2DataLoader.RecordsToEvents(records);
            Log($"Converted to {events.Count:N0} events");

            // Run backtest
            var result = RunOnEvents(events, Path.GetFileName(dataFilePath));

            result.WallClockMs = (long)(DateTime.UtcNow - startTime).TotalMilliseconds;
            result.EventsPerSecond = result.TotalEvents * 1000.0 / Math.Max(1, result.WallClockMs);
            result.SequenceGaps = loadStats.SequenceGaps;

            return result;
        }

        /// <summary>
        /// Run backtest on pre-loaded events
        /// </summary>
        public BacktestResult RunOnEvents(List<L2Event> events, string dataName = "events")
        {
            Initialize(dataName);

            if (events == null || events.Count == 0)
            {
                Log("No events to process");
                return _result;
            }

            _result.TotalEvents = events.Count;
            _result.DataStartMs = events[0].TimestampMs;
            _result.DataEndMs = events[events.Count - 1].TimestampMs;

            Log($"Processing {events.Count:N0} events...");

            foreach (var evt in events)
            {
                ProcessEvent(evt);
            }

            // Close any remaining open positions
            var openPositions = _positionManager.GetOpenPositions();
            foreach (var pos in openPositions)
            {
                decimal exitPrice = pos.Side == PositionSide.Long ? _orderBook.BestBid : _orderBook.BestAsk;
                _positionManager.ClosePosition(pos, exitPrice, _orderBook.Timestamp, _orderBook.Sequence, CloseReason.Manual);
            }

            FinalizeResults();

            return _result;
        }

        private void Initialize(string dataName)
        {
            _signalGenerator = new SignalGenerator(_signalConfig);
            _positionManager = new PositionManager(_positionConfig);
            _positionManager.Capital = _config.InitialCapital;

            _orderBook = new L2OrderBook(_config.Symbol, _config.TickSize);
            _equity = _config.InitialCapital;
            _peakEquity = _equity;
            _signalCount = 0;

            _result = new BacktestResult
            {
                RunId = $"BT-{DateTime.UtcNow:yyyyMMdd-HHmmss}",
                RunTime = DateTime.UtcNow,
                DataFile = dataName,
                Config = _config,
                SignalConfig = _signalConfig,
                PositionConfig = _positionConfig
            };

            // Initial equity point
            _result.EquityCurve.Add(new EquityPoint
            {
                TimestampMs = 0,
                TradeNumber = 0,
                Equity = _equity,
                Drawdown = 0,
                DrawdownPercent = 0
            });
        }

        private void ProcessEvent(L2Event evt)
        {
            // Update order book
            _orderBook.ApplyEvent(evt);

            if (evt.IsSnapshot)
                _result.SnapshotEvents++;
            else
                _result.DeltaEvents++;

            // Update existing positions (check TP/SL/timeout)
            var closedPositions = _positionManager.UpdatePositions(_orderBook, evt.TimestampMs);
            foreach (var closed in closedPositions)
            {
                RecordTrade(closed);
            }

            // Skip signal generation if we have open position (no pyramiding by default)
            if (_positionManager.HasOpenPosition(_config.Symbol))
                return;

            // Generate signal
            var signal = _signalGenerator.Calculate(_orderBook, _config.TickSize);
            _signalCount++;
            _result.TotalSignalsEvaluated++;

            // Log signal if enabled
            if (_config.WriteSignalLog)
            {
                var logEntry = CreateSignalLogEntry(signal);
                _result.SignalLog.Add(logEntry);
            }

            // Track signal statistics
            if (!signal.IsValid)
            {
                if (signal.InvalidReason?.Contains("disagreement") == true)
                    _result.FilteredByAgreement++;
                else if (signal.InvalidReason?.Contains("spread") == true)
                    _result.FilteredBySpread++;
                else if (signal.InvalidReason?.Contains("depth") == true)
                    _result.FilteredByDepth++;
                return;
            }

            _result.ValidSignals++;
            if (signal.Direction == SignalDirection.Buy)
                _result.BuySignals++;
            else if (signal.Direction == SignalDirection.Sell)
                _result.SellSignals++;

            // Open position
            var position = _positionManager.OpenPosition(signal, _config.TickSize);
            if (position != null)
            {
                if (_config.WriteSignalLog && _result.SignalLog.Count > 0)
                {
                    var lastEntry = _result.SignalLog[_result.SignalLog.Count - 1];
                    lastEntry.PositionTaken = true;
                    lastEntry.PositionId = position.Id;
                }

                if (_config.Verbose)
                {
                    Log($"[{evt.TimestampMs}] ENTRY {position.Side} {position.Quantity}@{position.EntryPrice:F4} " +
                        $"TP={position.TakeProfitPrice:F4} SL={position.StopLossPrice:F4}");
                }
            }
        }

        private SignalLogEntry CreateSignalLogEntry(ImbalanceSignal signal)
        {
            return new SignalLogEntry
            {
                TimestampMs = signal.TimestampMs,
                Sequence = signal.Sequence,
                BestBid = signal.BestBid,
                BestAsk = signal.BestAsk,
                BuySideAvg5 = signal.BuySideAvg,
                SellSideAvg5 = signal.SellSideAvg,
                ImbalanceRatio5 = signal.ImbalanceRatio,
                BuySideAvg10 = signal.BuySideAvgExtended,
                SellSideAvg10 = signal.SellSideAvgExtended,
                ImbalanceRatio10 = signal.ImbalanceRatioExtended,
                Direction5 = signal.PrimaryDirection,
                Direction10 = signal.ExtendedDirection,
                DirectionsAgree = signal.DirectionsAgree,
                FinalDirection = signal.Direction,
                Strength = signal.Strength,
                IsValid = signal.IsValid,
                InvalidReason = signal.InvalidReason,
                PositionTaken = false,
                PositionId = null
            };
        }

        private void RecordTrade(Position position)
        {
            // Apply commissions
            decimal commission = _config.CommissionPerTrade +
                (position.Quantity * position.EntryPrice * _config.CommissionRate * 2); // Entry + exit

            decimal netPnL = position.RealizedPnL - commission;
            _result.TotalCommissions += commission;
            _result.GrossPnL += position.RealizedPnL;

            // Update equity
            _equity += netPnL;

            // Track drawdown
            if (_equity > _peakEquity)
                _peakEquity = _equity;

            decimal drawdown = _peakEquity - _equity;
            decimal drawdownPct = _peakEquity > 0 ? drawdown / _peakEquity : 0;

            if (drawdown > _result.MaxDrawdown)
            {
                _result.MaxDrawdown = drawdown;
                _result.MaxDrawdownPercent = drawdownPct;
            }

            // Record equity point
            if (_config.WriteEquityCurve)
            {
                _result.EquityCurve.Add(new EquityPoint
                {
                    TimestampMs = position.ExitTimestampMs ?? 0,
                    TradeNumber = _result.TotalTrades + 1,
                    Equity = _equity,
                    Drawdown = drawdown,
                    DrawdownPercent = drawdownPct
                });
            }

            // Record trade
            _result.Trades.Add(new TradeResult { Position = position });
            _result.TotalTrades++;

            if (position.RealizedPnL > 0)
                _result.Winners++;
            else if (position.RealizedPnL < 0)
                _result.Losers++;
            else
                _result.Breakeven++;

            switch (position.CloseReason)
            {
                case CloseReason.TakeProfit:
                    _result.TakeProfitExits++;
                    break;
                case CloseReason.StopLoss:
                    _result.StopLossExits++;
                    break;
                case CloseReason.Timeout:
                    _result.TimeoutExits++;
                    break;
            }

            if (_config.Verbose)
            {
                Log($"[{position.ExitTimestampMs}] EXIT {position.CloseReason}: " +
                    $"PnL={position.RealizedPnL:+0.00;-0.00} Hold={position.HoldTimeMs}ms");
            }
        }

        private void FinalizeResults()
        {
            _result.NetPnL = _result.GrossPnL - _result.TotalCommissions;

            if (_result.TotalTrades > 0)
            {
                _result.WinRate = (decimal)_result.Winners / _result.TotalTrades;
                _result.AvgPnLPerTrade = _result.NetPnL / _result.TotalTrades;
                _result.ExpectedValue = _result.AvgPnLPerTrade;

                var trades = _result.Trades;
                var wins = trades.Where(t => t.IsWin).Select(t => t.Position.RealizedPnL).ToList();
                var losses = trades.Where(t => t.IsLoss).Select(t => t.Position.RealizedPnL).ToList();

                _result.AvgWin = wins.Count > 0 ? wins.Average() : 0;
                _result.AvgLoss = losses.Count > 0 ? losses.Average() : 0;

                if (_result.AvgLoss != 0 && _result.Losers > 0)
                    _result.ProfitFactor = Math.Abs((_result.AvgWin * _result.Winners) / (_result.AvgLoss * _result.Losers));

                var holdTimes = trades.Select(t => (double)t.Position.HoldTimeMs).ToList();
                _result.AvgHoldTimeMs = holdTimes.Average();
                _result.MinHoldTimeMs = (long)holdTimes.Min();
                _result.MaxHoldTimeMs = (long)holdTimes.Max();
            }

            // Write output files
            WriteOutputFiles();
        }

        private void WriteOutputFiles()
        {
            if (!Directory.Exists(_config.OutputDirectory))
                Directory.CreateDirectory(_config.OutputDirectory);

            string prefix = $"{_config.OutputDirectory}/{_result.RunId}";

            // Write trade log
            if (_config.WriteTradeLog && _result.Trades.Count > 0)
            {
                string tradePath = $"{prefix}_trades.csv";
                using (var writer = new StreamWriter(tradePath))
                {
                    writer.WriteLine(TradeResult.CsvHeader);
                    foreach (var trade in _result.Trades)
                        writer.WriteLine(trade.ToString());
                }
                Log($"Trade log: {tradePath}");
            }

            // Write signal log
            if (_config.WriteSignalLog && _result.SignalLog.Count > 0)
            {
                string signalPath = $"{prefix}_signals.csv";
                using (var writer = new StreamWriter(signalPath))
                {
                    writer.WriteLine(SignalLogEntry.CsvHeader);
                    foreach (var entry in _result.SignalLog)
                        writer.WriteLine(entry.ToCsv());
                }
                Log($"Signal log: {signalPath}");
            }

            // Write equity curve
            if (_config.WriteEquityCurve && _result.EquityCurve.Count > 0)
            {
                string equityPath = $"{prefix}_equity.csv";
                using (var writer = new StreamWriter(equityPath))
                {
                    writer.WriteLine(EquityPoint.CsvHeader);
                    foreach (var point in _result.EquityCurve)
                        writer.WriteLine(point.ToCsv());
                }
                Log($"Equity curve: {equityPath}");
            }

            // Write summary
            string summaryPath = $"{prefix}_summary.txt";
            File.WriteAllText(summaryPath, _result.GetSummary());
            Log($"Summary: {summaryPath}");
        }

        private void Log(string message)
        {
            OnLog?.Invoke(this, message);
        }
    }
}
