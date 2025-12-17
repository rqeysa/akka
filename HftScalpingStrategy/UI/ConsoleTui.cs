// Console TUI - Text-based user interface for debugging and replay
// Provides real-time visualization of order book, signals, and positions

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HftScalpingStrategy.Backtest;
using HftScalpingStrategy.Core;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.UI
{
    /// <summary>
    /// TUI display mode
    /// </summary>
    public enum TuiMode
    {
        OrderBook,      // Show order book + signals
        Trades,         // Show trade history
        Metrics,        // Show real-time metrics
        Help            // Show help
    }

    /// <summary>
    /// Console-based TUI for strategy debugging
    /// </summary>
    public class ConsoleTui
    {
        private readonly ReplayEngine _replayEngine;
        private readonly SignalGenerator _signalGenerator;
        private readonly PositionManager _positionManager;
        private readonly SignalConfig _signalConfig;
        private readonly PositionConfig _positionConfig;
        private readonly decimal _tickSize;
        private readonly string _symbol;

        private L2OrderBook _currentBook;
        private ImbalanceSignal _currentSignal;
        private Position _currentPosition;
        private TuiMode _mode = TuiMode.OrderBook;
        private bool _isRunning;
        private bool _autoRun;
        private int _stepSize = 1;
        private CancellationTokenSource _cts;

        // Metrics
        private int _totalSignals;
        private int _validSignals;
        private int _totalTrades;
        private int _winners;
        private int _losers;
        private decimal _totalPnL;
        private long _startTimeMs;
        private long _currentTimeMs;

        // Display settings
        private const int BookDepth = 10;
        private const int RefreshRateMs = 50;

        public ConsoleTui(
            string symbol,
            decimal tickSize,
            SignalConfig signalConfig = null,
            PositionConfig positionConfig = null)
        {
            _symbol = symbol;
            _tickSize = tickSize;
            _signalConfig = signalConfig ?? new SignalConfig();
            _positionConfig = positionConfig ?? new PositionConfig();

            _replayEngine = new ReplayEngine(new ReplayConfig
            {
                Symbol = symbol,
                TickSize = tickSize,
                SpeedMode = ReplaySpeed.MaxSpeed,
                DetectGaps = true
            });

            _signalGenerator = new SignalGenerator(_signalConfig);
            _positionManager = new PositionManager(_positionConfig);

            // Wire up events
            _replayEngine.OnEvent += HandleReplayEvent;
            _replayEngine.OnGapDetected += (s, e) => { /* Log gap */ };
            _positionManager.OnPositionOpened += (s, e) => _totalTrades++;
            _positionManager.OnPositionClosed += HandlePositionClosed;
        }

        /// <summary>
        /// Load data file
        /// </summary>
        public void LoadData(string filePath, L2LoadOptions options = null)
        {
            Console.WriteLine($"Loading {filePath}...");
            _replayEngine.LoadFromFile(filePath, options);
            Console.WriteLine($"Loaded {_replayEngine.TotalEvents:N0} events");
            _startTimeMs = _replayEngine.PeekEvent(0)?.TimestampMs ?? 0;
        }

        /// <summary>
        /// Load events directly
        /// </summary>
        public void LoadEvents(List<L2Event> events)
        {
            _replayEngine.LoadEvents(events);
            _startTimeMs = events.Count > 0 ? events[0].TimestampMs : 0;
        }

        /// <summary>
        /// Run the TUI
        /// </summary>
        public async Task RunAsync()
        {
            _isRunning = true;
            Console.CursorVisible = false;

            try
            {
                // Initial draw
                DrawScreen();

                while (_isRunning)
                {
                    // Handle input
                    if (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true);
                        HandleInput(key);
                    }

                    // Auto-run mode
                    if (_autoRun && _replayEngine.State != ReplayState.Finished)
                    {
                        _replayEngine.Step(_stepSize);
                        DrawScreen();
                        await Task.Delay(RefreshRateMs);
                    }
                    else
                    {
                        await Task.Delay(50);
                    }
                }
            }
            finally
            {
                Console.CursorVisible = true;
                Console.Clear();
            }
        }

        private void HandleInput(ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.Q:
                case ConsoleKey.Escape:
                    _isRunning = false;
                    break;

                case ConsoleKey.Spacebar:
                    _autoRun = !_autoRun;
                    DrawScreen();
                    break;

                case ConsoleKey.RightArrow:
                case ConsoleKey.N:
                    _replayEngine.Step(_stepSize);
                    DrawScreen();
                    break;

                case ConsoleKey.LeftArrow:
                case ConsoleKey.P:
                    // Step back (seek to previous index)
                    int newIndex = Math.Max(0, _replayEngine.CurrentIndex - _stepSize - 1);
                    _replayEngine.SeekToIndex(newIndex);
                    DrawScreen();
                    break;

                case ConsoleKey.D1:
                    _stepSize = 1;
                    DrawScreen();
                    break;

                case ConsoleKey.D2:
                    _stepSize = 10;
                    DrawScreen();
                    break;

                case ConsoleKey.D3:
                    _stepSize = 100;
                    DrawScreen();
                    break;

                case ConsoleKey.D4:
                    _stepSize = 1000;
                    DrawScreen();
                    break;

                case ConsoleKey.R:
                    _replayEngine.Reset();
                    ResetMetrics();
                    DrawScreen();
                    break;

                case ConsoleKey.O:
                    _mode = TuiMode.OrderBook;
                    DrawScreen();
                    break;

                case ConsoleKey.T:
                    _mode = TuiMode.Trades;
                    DrawScreen();
                    break;

                case ConsoleKey.M:
                    _mode = TuiMode.Metrics;
                    DrawScreen();
                    break;

                case ConsoleKey.H:
                case ConsoleKey.F1:
                    _mode = TuiMode.Help;
                    DrawScreen();
                    break;

                case ConsoleKey.Home:
                    _replayEngine.SeekToIndex(0);
                    ResetMetrics();
                    DrawScreen();
                    break;

                case ConsoleKey.End:
                    _replayEngine.SeekToIndex(_replayEngine.TotalEvents - 1);
                    DrawScreen();
                    break;
            }
        }

        private void HandleReplayEvent(object sender, ReplayEventArgs e)
        {
            _currentBook = e.CurrentBook;
            _currentTimeMs = e.Event.TimestampMs;

            // Update positions
            var closedPositions = _positionManager.UpdatePositions(_currentBook, _currentTimeMs);

            // Generate signal if no open position
            if (!_positionManager.HasOpenPosition(_symbol))
            {
                _currentSignal = _signalGenerator.Calculate(_currentBook, _tickSize);
                _totalSignals++;

                if (_currentSignal.IsValid)
                {
                    _validSignals++;

                    // Open position
                    var position = _positionManager.OpenPosition(_currentSignal, _tickSize);
                    if (position != null)
                    {
                        _currentPosition = position;
                    }
                }
            }
            else
            {
                _currentPosition = _positionManager.GetOpenPosition(_symbol);
                if (_currentPosition != null)
                    _currentPosition.UpdateUnrealizedPnL(_currentBook.MidPrice);
            }
        }

        private void HandlePositionClosed(object sender, PositionEventArgs e)
        {
            _totalPnL += e.Position.RealizedPnL;
            if (e.Position.RealizedPnL > 0)
                _winners++;
            else if (e.Position.RealizedPnL < 0)
                _losers++;

            _currentPosition = null;
        }

        private void ResetMetrics()
        {
            _totalSignals = 0;
            _validSignals = 0;
            _totalTrades = 0;
            _winners = 0;
            _losers = 0;
            _totalPnL = 0;
            _positionManager.Reset();
            _currentPosition = null;
            _currentSignal = null;
            _currentBook = null;
        }

        private void DrawScreen()
        {
            Console.SetCursorPosition(0, 0);
            var sb = new StringBuilder();

            // Header
            DrawHeader(sb);

            // Mode-specific content
            switch (_mode)
            {
                case TuiMode.OrderBook:
                    DrawOrderBookMode(sb);
                    break;
                case TuiMode.Trades:
                    DrawTradesMode(sb);
                    break;
                case TuiMode.Metrics:
                    DrawMetricsMode(sb);
                    break;
                case TuiMode.Help:
                    DrawHelpMode(sb);
                    break;
            }

            // Status bar
            DrawStatusBar(sb);

            Console.Write(sb.ToString());
        }

        private void DrawHeader(StringBuilder sb)
        {
            sb.AppendLine("╔══════════════════════════════════════════════════════════════════════════════╗");
            sb.AppendLine($"║  HFT SCALPING STRATEGY - {_symbol,-10} | Tick: {_tickSize,-8}                        ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            // Progress bar
            var stats = _replayEngine.Stats;
            int progress = (int)(stats.Progress * 50);
            string progressBar = new string('█', progress) + new string('░', 50 - progress);
            sb.AppendLine($"║  [{progressBar}] {stats.Progress:P0}  ║");

            // Event info
            sb.AppendLine($"║  Event: {_replayEngine.CurrentIndex:N0} / {_replayEngine.TotalEvents:N0}  " +
                         $"Time: {FormatTimestamp(_currentTimeMs)}  " +
                         $"Step: {_stepSize,-4}  " +
                         $"State: {_replayEngine.State,-10} ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
        }

        private void DrawOrderBookMode(StringBuilder sb)
        {
            sb.AppendLine("║  [O]rderBook  [T]rades  [M]etrics  [H]elp                                    ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            if (_currentBook == null)
            {
                sb.AppendLine("║                        No order book data loaded                            ║");
                for (int i = 0; i < 20; i++)
                    sb.AppendLine("║                                                                              ║");
                return;
            }

            // Order book display
            var bids = _currentBook.GetTopBids(BookDepth);
            var asks = _currentBook.GetTopAsks(BookDepth);

            sb.AppendLine("║  ╔═══════════════════════════════╦═══════════════════════════════╗          ║");
            sb.AppendLine("║  ║         BIDS (Buy)            ║         ASKS (Sell)           ║          ║");
            sb.AppendLine("║  ╠═══════════════════════════════╬═══════════════════════════════╣          ║");
            sb.AppendLine("║  ║   Price       Qty    Orders   ║   Price       Qty    Orders   ║          ║");
            sb.AppendLine("║  ╠═══════════════════════════════╬═══════════════════════════════╣          ║");

            for (int i = 0; i < BookDepth; i++)
            {
                string bidStr = i < bids.Count
                    ? $"{bids[i].Price,10:F4} {bids[i].Quantity,8:F2} {bids[i].OrderCount,6}"
                    : "                              ";
                string askStr = i < asks.Count
                    ? $"{asks[i].Price,10:F4} {asks[i].Quantity,8:F2} {asks[i].OrderCount,6}"
                    : "                              ";

                sb.AppendLine($"║  ║ {bidStr} ║ {askStr} ║          ║");
            }

            sb.AppendLine("║  ╚═══════════════════════════════╩═══════════════════════════════╝          ║");

            // Signal info
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  SIGNAL ANALYSIS                                                             ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            if (_currentSignal != null)
            {
                string dir5 = _currentSignal.PrimaryDirection.ToString().PadRight(4);
                string dir10 = _currentSignal.ExtendedDirection.ToString().PadRight(4);
                string agree = _currentSignal.DirectionsAgree ? "YES" : "NO ";
                string valid = _currentSignal.IsValid ? "YES" : "NO ";
                string finalDir = _currentSignal.Direction.ToString().PadRight(4);

                sb.AppendLine($"║  Top5:  BuyAvg={_currentSignal.BuySideAvg,8:F2}  SellAvg={_currentSignal.SellSideAvg,8:F2}  " +
                             $"Ratio={_currentSignal.ImbalanceRatio:P1}  Dir={dir5}  ║");
                sb.AppendLine($"║  Top10: BuyAvg={_currentSignal.BuySideAvgExtended,8:F2}  SellAvg={_currentSignal.SellSideAvgExtended,8:F2}  " +
                             $"Ratio={_currentSignal.ImbalanceRatioExtended:P1}  Dir={dir10}  ║");
                sb.AppendLine($"║  Agreement: {agree}  Strength: {_currentSignal.Strength:P0}  " +
                             $"Valid: {valid}  Final: {finalDir}                         ║");

                if (!_currentSignal.IsValid && !string.IsNullOrEmpty(_currentSignal.InvalidReason))
                {
                    string reason = _currentSignal.InvalidReason;
                    if (reason.Length > 60) reason = reason.Substring(0, 57) + "...";
                    sb.AppendLine($"║  Reason: {reason,-67} ║");
                }
                else
                {
                    sb.AppendLine($"║  Entry: {_currentSignal.EntryPrice:F4}  TP: {_currentSignal.TakeProfitPrice:F4}  " +
                                 $"SL: {_currentSignal.StopLossPrice:F4}                              ║");
                }
            }
            else
            {
                sb.AppendLine("║  No signal data                                                              ║");
                sb.AppendLine("║                                                                              ║");
                sb.AppendLine("║                                                                              ║");
                sb.AppendLine("║                                                                              ║");
            }

            // Position info
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  CURRENT POSITION                                                            ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            if (_currentPosition != null && _currentPosition.State == PositionState.Open)
            {
                long holdTime = _currentTimeMs - _currentPosition.EntryTimestampMs;
                long timeToTimeout = _currentPosition.TimeoutTimestampMs - _currentTimeMs;

                sb.AppendLine($"║  {_currentPosition.Id}: {_currentPosition.Side} {_currentPosition.Quantity:F4} @ {_currentPosition.EntryPrice:F4}            ║");
                sb.AppendLine($"║  TP: {_currentPosition.TakeProfitPrice:F4}  SL: {_currentPosition.StopLossPrice:F4}  " +
                             $"UnrealPnL: {_currentPosition.UnrealizedPnL:+0.0000;-0.0000}                     ║");
                sb.AppendLine($"║  Hold: {holdTime}ms / 5000ms  Timeout in: {Math.Max(0, timeToTimeout)}ms                          ║");
            }
            else
            {
                sb.AppendLine("║  No open position                                                            ║");
                sb.AppendLine("║                                                                              ║");
                sb.AppendLine("║                                                                              ║");
            }
        }

        private void DrawTradesMode(StringBuilder sb)
        {
            sb.AppendLine("║  [O]rderBook  [T]rades  [M]etrics  [H]elp                                    ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  TRADE HISTORY                                                               ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  Side    Qty       Entry       Exit        PnL     Hold(ms)  Reason         ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            var trades = _positionManager.GetTradeHistory();
            var recentTrades = trades.Skip(Math.Max(0, trades.Count - 15)).Take(15).Reverse();

            foreach (var trade in recentTrades)
            {
                var p = trade.Position;
                string side = p.Side == PositionSide.Long ? "LONG " : "SHORT";
                string pnlStr = p.RealizedPnL >= 0 ? $"+{p.RealizedPnL:F4}" : $"{p.RealizedPnL:F4}";
                string reason = p.CloseReason?.ToString() ?? "";
                reason = reason.Length > 12 ? reason.Substring(0, 12) : reason.PadRight(12);

                sb.AppendLine($"║  {side} {p.Quantity,8:F4} {p.EntryPrice,10:F4} {p.ExitPrice,10:F4} {pnlStr,10} {p.HoldTimeMs,8} {reason}  ║");
            }

            int remaining = 15 - recentTrades.Count();
            for (int i = 0; i < remaining; i++)
            {
                sb.AppendLine("║                                                                              ║");
            }

            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            // Quick stats
            decimal winRate = _totalTrades > 0 ? (decimal)_winners / _totalTrades : 0;
            sb.AppendLine($"║  Total: {_totalTrades}  W: {_winners}  L: {_losers}  WinRate: {winRate:P1}  " +
                         $"PnL: {_totalPnL:+0.00;-0.00}                          ║");
        }

        private void DrawMetricsMode(StringBuilder sb)
        {
            sb.AppendLine("║  [O]rderBook  [T]rades  [M]etrics  [H]elp                                    ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  REAL-TIME METRICS                                                           ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            var stats = _positionManager.GetStats();
            var replayStats = _replayEngine.Stats;

            sb.AppendLine("║  ┌─────────────────────────────────────────────────────────────────────────┐ ║");
            sb.AppendLine("║  │ SIGNALS                                                                 │ ║");
            sb.AppendLine($"║  │   Total Evaluated: {_totalSignals,10:N0}                                        │ ║");
            sb.AppendLine($"║  │   Valid Signals:   {_validSignals,10:N0}                                        │ ║");
            decimal signalRate = _totalSignals > 0 ? (decimal)_validSignals / _totalSignals : 0;
            sb.AppendLine($"║  │   Signal Rate:     {signalRate,10:P2}                                        │ ║");
            sb.AppendLine("║  └─────────────────────────────────────────────────────────────────────────┘ ║");

            sb.AppendLine("║  ┌─────────────────────────────────────────────────────────────────────────┐ ║");
            sb.AppendLine("║  │ TRADES                                                                  │ ║");
            sb.AppendLine($"║  │   Total:     {stats.TotalTrades,10:N0}                                             │ ║");
            sb.AppendLine($"║  │   Winners:   {stats.Winners,10:N0}                                             │ ║");
            sb.AppendLine($"║  │   Losers:    {stats.Losers,10:N0}                                             │ ║");
            sb.AppendLine($"║  │   Win Rate:  {stats.WinRate,10:P2}                                             │ ║");
            sb.AppendLine("║  └─────────────────────────────────────────────────────────────────────────┘ ║");

            sb.AppendLine("║  ┌─────────────────────────────────────────────────────────────────────────┐ ║");
            sb.AppendLine("║  │ P&L                                                                     │ ║");
            sb.AppendLine($"║  │   Total PnL:   {stats.TotalPnL,12:+0.0000;-0.0000}                                       │ ║");
            sb.AppendLine($"║  │   Avg PnL:     {stats.AvgPnL,12:+0.0000;-0.0000}                                       │ ║");
            sb.AppendLine($"║  │   Avg Win:     {stats.AvgWin,12:+0.0000;-0.0000}                                       │ ║");
            sb.AppendLine($"║  │   Avg Loss:    {stats.AvgLoss,12:+0.0000;-0.0000}                                       │ ║");
            sb.AppendLine($"║  │   EV/Trade:    {stats.ExpectedValue,12:+0.0000;-0.0000}                                       │ ║");
            sb.AppendLine("║  └─────────────────────────────────────────────────────────────────────────┘ ║");

            sb.AppendLine("║  ┌─────────────────────────────────────────────────────────────────────────┐ ║");
            sb.AppendLine("║  │ EXIT BREAKDOWN                                                          │ ║");
            sb.AppendLine($"║  │   Take Profit: {stats.TakeProfitCount,10:N0}                                         │ ║");
            sb.AppendLine($"║  │   Stop Loss:   {stats.StopLossCount,10:N0}                                         │ ║");
            sb.AppendLine($"║  │   Timeout:     {stats.TimeoutCount,10:N0}                                         │ ║");
            sb.AppendLine("║  └─────────────────────────────────────────────────────────────────────────┘ ║");

            sb.AppendLine("║  ┌─────────────────────────────────────────────────────────────────────────┐ ║");
            sb.AppendLine("║  │ HOLD TIMES (ms)                                                         │ ║");
            sb.AppendLine($"║  │   Average: {stats.AvgHoldTimeMs,10:F0}   Min: {stats.MinHoldTimeMs,8}   Max: {stats.MaxHoldTimeMs,8}    │ ║");
            sb.AppendLine("║  └─────────────────────────────────────────────────────────────────────────┘ ║");
        }

        private void DrawHelpMode(StringBuilder sb)
        {
            sb.AppendLine("║  [O]rderBook  [T]rades  [M]etrics  [H]elp                                    ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║  KEYBOARD CONTROLS                                                           ║");
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");
            sb.AppendLine("║                                                                              ║");
            sb.AppendLine("║  PLAYBACK                                                                    ║");
            sb.AppendLine("║    Space       - Toggle auto-play                                            ║");
            sb.AppendLine("║    → or N      - Step forward                                                ║");
            sb.AppendLine("║    ← or P      - Step backward                                               ║");
            sb.AppendLine("║    Home        - Go to beginning                                             ║");
            sb.AppendLine("║    End         - Go to end                                                   ║");
            sb.AppendLine("║    R           - Reset replay                                                ║");
            sb.AppendLine("║                                                                              ║");
            sb.AppendLine("║  STEP SIZE                                                                   ║");
            sb.AppendLine("║    1           - Step 1 event                                                ║");
            sb.AppendLine("║    2           - Step 10 events                                              ║");
            sb.AppendLine("║    3           - Step 100 events                                             ║");
            sb.AppendLine("║    4           - Step 1000 events                                            ║");
            sb.AppendLine("║                                                                              ║");
            sb.AppendLine("║  VIEWS                                                                       ║");
            sb.AppendLine("║    O           - Order book view                                             ║");
            sb.AppendLine("║    T           - Trade history view                                          ║");
            sb.AppendLine("║    M           - Metrics view                                                ║");
            sb.AppendLine("║    H or F1     - Help (this screen)                                          ║");
            sb.AppendLine("║                                                                              ║");
            sb.AppendLine("║  GENERAL                                                                     ║");
            sb.AppendLine("║    Q or Esc    - Quit                                                        ║");
            sb.AppendLine("║                                                                              ║");
        }

        private void DrawStatusBar(StringBuilder sb)
        {
            sb.AppendLine("╠══════════════════════════════════════════════════════════════════════════════╣");

            string autoStr = _autoRun ? "AUTO" : "STEP";
            string posStr = _currentPosition != null ? "POS:OPEN" : "POS:NONE";
            decimal winRate = _totalTrades > 0 ? (decimal)_winners / _totalTrades : 0;

            sb.AppendLine($"║  [{autoStr}] {posStr}  Trades:{_totalTrades}  Win:{winRate:P0}  " +
                         $"PnL:{_totalPnL:+0.00;-0.00}  | Q:Quit Space:Toggle →:Step         ║");
            sb.AppendLine("╚══════════════════════════════════════════════════════════════════════════════╝");
        }

        private string FormatTimestamp(long timestampMs)
        {
            if (timestampMs == 0) return "N/A";
            var dt = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
            return dt.ToString("HH:mm:ss.fff");
        }
    }

    /// <summary>
    /// CLI entry point for TUI
    /// </summary>
    public static class TuiCli
    {
        public static async Task<int> RunAsync(string[] args)
        {
            string dataFile = null;
            string symbol = "BTCUSD";
            decimal tickSize = 0.01m;
            decimal threshold = 0.6m;
            bool requireAgreement = false;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                switch (arg)
                {
                    case "-d":
                    case "--data":
                        if (i + 1 < args.Length) dataFile = args[++i];
                        break;
                    case "-s":
                    case "--symbol":
                        if (i + 1 < args.Length) symbol = args[++i];
                        break;
                    case "-t":
                    case "--tick":
                        if (i + 1 < args.Length) tickSize = decimal.Parse(args[++i]);
                        break;
                    case "--threshold":
                        if (i + 1 < args.Length) threshold = decimal.Parse(args[++i]);
                        break;
                    case "--require-agreement":
                        requireAgreement = true;
                        break;
                }
            }

            if (string.IsNullOrEmpty(dataFile))
            {
                Console.WriteLine("Usage: dotnet run -- tui -d <data_file> [options]");
                Console.WriteLine("Options:");
                Console.WriteLine("  -d, --data <file>       Data file (required)");
                Console.WriteLine("  -s, --symbol <sym>      Symbol (default: BTCUSD)");
                Console.WriteLine("  -t, --tick <size>       Tick size (default: 0.01)");
                Console.WriteLine("  --threshold <ratio>     Imbalance threshold (default: 0.6)");
                Console.WriteLine("  --require-agreement     Require top5/top10 agreement");
                return 1;
            }

            if (!File.Exists(dataFile))
            {
                Console.WriteLine($"Error: File not found: {dataFile}");
                return 1;
            }

            var signalConfig = new SignalConfig
            {
                TopLevels = 5,
                ExtendedLevels = 10,
                ImbalanceThreshold = threshold,
                RequireDirectionAgreement = requireAgreement,
                UseExtendedLevels = true
            };

            var positionConfig = new PositionConfig
            {
                FixedPositionSize = 1.0m
            };

            Console.Clear();
            var tui = new ConsoleTui(symbol, tickSize, signalConfig, positionConfig);
            tui.LoadData(dataFile);

            Console.WriteLine("Press any key to start TUI...");
            Console.ReadKey(true);
            Console.Clear();

            await tui.RunAsync();

            return 0;
        }
    }
}
