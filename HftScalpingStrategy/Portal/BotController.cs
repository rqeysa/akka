// Bot Controller - Central state management and control for the trading bot
// Manages bot lifecycle, configuration, and exposes state for the portal

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HftScalpingStrategy.Backtest;
using HftScalpingStrategy.Core;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.Portal
{
    /// <summary>
    /// Bot operating mode
    /// </summary>
    public enum BotMode
    {
        Stopped,
        Replay,     // Replaying historical data
        Live,       // Live trading (when broker connected)
        Paused
    }

    /// <summary>
    /// Bot configuration that can be modified at runtime
    /// </summary>
    public class BotConfig
    {
        // Symbol settings
        public string Symbol { get; set; } = "BTCUSD";
        public decimal TickSize { get; set; } = 0.01m;

        // Signal parameters
        public int TopLevels { get; set; } = 5;
        public int ExtendedLevels { get; set; } = 10;
        public decimal ImbalanceThreshold { get; set; } = 0.6m;
        public bool RequireAgreement { get; set; } = false;
        public bool UseExtendedLevels { get; set; } = true;

        // Position parameters
        public decimal PositionSize { get; set; } = 1.0m;
        public bool UsePercentageSizing { get; set; } = false;
        public decimal CapitalPercentage { get; set; } = 0.02m;
        public decimal InitialCapital { get; set; } = 100000m;

        // Replay settings
        public int ReplaySpeedMs { get; set; } = 100; // ms between events
        public int StepSize { get; set; } = 1;

        public SignalConfig ToSignalConfig()
        {
            return new SignalConfig
            {
                TopLevels = TopLevels,
                ExtendedLevels = ExtendedLevels,
                ImbalanceThreshold = ImbalanceThreshold,
                RequireDirectionAgreement = RequireAgreement,
                UseExtendedLevels = UseExtendedLevels
            };
        }

        public PositionConfig ToPositionConfig()
        {
            return new PositionConfig
            {
                FixedPositionSize = PositionSize,
                UsePercentageSizing = UsePercentageSizing,
                CapitalPercentage = CapitalPercentage
            };
        }
    }

    /// <summary>
    /// Current bot state snapshot for UI
    /// </summary>
    public class BotState
    {
        public BotMode Mode { get; set; }
        public bool IsRunning { get; set; }
        public long CurrentTimestamp { get; set; }
        public int CurrentEventIndex { get; set; }
        public int TotalEvents { get; set; }
        public double Progress { get; set; }

        // Order book state
        public List<LevelData> Bids { get; set; } = new List<LevelData>();
        public List<LevelData> Asks { get; set; } = new List<LevelData>();
        public decimal BestBid { get; set; }
        public decimal BestAsk { get; set; }
        public decimal MidPrice { get; set; }
        public decimal Spread { get; set; }

        // Signal state
        public SignalData CurrentSignal { get; set; }

        // Position state
        public PositionData CurrentPosition { get; set; }

        // Metrics
        public MetricsData Metrics { get; set; }

        // Recent trades
        public List<TradeData> RecentTrades { get; set; } = new List<TradeData>();

        // Recent log messages
        public List<LogEntry> RecentLogs { get; set; } = new List<LogEntry>();
    }

    public class LevelData
    {
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public int OrderCount { get; set; }
    }

    public class SignalData
    {
        public decimal BuySideAvg5 { get; set; }
        public decimal SellSideAvg5 { get; set; }
        public decimal ImbalanceRatio5 { get; set; }
        public string Direction5 { get; set; }
        public decimal BuySideAvg10 { get; set; }
        public decimal SellSideAvg10 { get; set; }
        public decimal ImbalanceRatio10 { get; set; }
        public string Direction10 { get; set; }
        public bool DirectionsAgree { get; set; }
        public string FinalDirection { get; set; }
        public decimal Strength { get; set; }
        public bool IsValid { get; set; }
        public string InvalidReason { get; set; }
        public decimal EntryPrice { get; set; }
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }
    }

    public class PositionData
    {
        public string Id { get; set; }
        public string Side { get; set; }
        public decimal Quantity { get; set; }
        public decimal EntryPrice { get; set; }
        public decimal CurrentPrice { get; set; }
        public decimal TakeProfitPrice { get; set; }
        public decimal StopLossPrice { get; set; }
        public decimal UnrealizedPnL { get; set; }
        public long EntryTimestamp { get; set; }
        public long TimeoutTimestamp { get; set; }
        public long HoldTimeMs { get; set; }
        public long TimeToTimeoutMs { get; set; }
    }

    public class MetricsData
    {
        public int TotalTrades { get; set; }
        public int Winners { get; set; }
        public int Losers { get; set; }
        public decimal WinRate { get; set; }
        public decimal TotalPnL { get; set; }
        public decimal AvgPnL { get; set; }
        public decimal AvgWin { get; set; }
        public decimal AvgLoss { get; set; }
        public decimal ExpectedValue { get; set; }
        public decimal MaxDrawdown { get; set; }
        public int TakeProfitCount { get; set; }
        public int StopLossCount { get; set; }
        public int TimeoutCount { get; set; }
        public double AvgHoldTimeMs { get; set; }
        public decimal Capital { get; set; }
        public int TotalSignals { get; set; }
        public int ValidSignals { get; set; }
        public double EventsPerSecond { get; set; }
    }

    public class TradeData
    {
        public string Id { get; set; }
        public long EntryTimestamp { get; set; }
        public long ExitTimestamp { get; set; }
        public string Side { get; set; }
        public decimal Quantity { get; set; }
        public decimal EntryPrice { get; set; }
        public decimal ExitPrice { get; set; }
        public decimal PnL { get; set; }
        public long HoldTimeMs { get; set; }
        public string CloseReason { get; set; }
    }

    public class LogEntry
    {
        public long Timestamp { get; set; }
        public string Level { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Event for state changes
    /// </summary>
    public class StateChangedEventArgs : EventArgs
    {
        public BotState State { get; }
        public StateChangedEventArgs(BotState state) => State = state;
    }

    /// <summary>
    /// Central bot controller
    /// </summary>
    public class BotController
    {
        private readonly object _lock = new object();
        private BotConfig _config;
        private BotMode _mode = BotMode.Stopped;

        // Components
        private ReplayEngine _replayEngine;
        private SignalGenerator _signalGenerator;
        private PositionManager _positionManager;
        private L2OrderBook _orderBook;

        // State
        private ImbalanceSignal _currentSignal;
        private Position _currentPosition;
        private List<TradeData> _allTrades = new List<TradeData>();
        private List<LogEntry> _logs = new List<LogEntry>();
        private int _totalSignals;
        private int _validSignals;
        private DateTime _runStartTime;
        private int _eventsProcessed;

        // Auto-run control
        private CancellationTokenSource _runCts;
        private Task _runTask;

        // Events
        public event EventHandler<StateChangedEventArgs> OnStateChanged;
        public event EventHandler<LogEntry> OnLog;

        public BotController()
        {
            _config = new BotConfig();
            InitializeComponents();
        }

        public BotConfig Config
        {
            get { lock (_lock) return _config; }
        }

        public BotMode Mode
        {
            get { lock (_lock) return _mode; }
        }

        private void InitializeComponents()
        {
            _signalGenerator = new SignalGenerator(_config.ToSignalConfig());
            _positionManager = new PositionManager(_config.ToPositionConfig());
            _positionManager.Capital = _config.InitialCapital;
            _orderBook = new L2OrderBook(_config.Symbol, _config.TickSize);

            _replayEngine = new ReplayEngine(new ReplayConfig
            {
                Symbol = _config.Symbol,
                TickSize = _config.TickSize,
                SpeedMode = ReplaySpeed.MaxSpeed,
                DetectGaps = true
            });

            _replayEngine.OnEvent += HandleReplayEvent;
            _positionManager.OnPositionClosed += HandlePositionClosed;
        }

        /// <summary>
        /// Update configuration (recreates components)
        /// </summary>
        public void UpdateConfig(BotConfig newConfig)
        {
            lock (_lock)
            {
                bool wasRunning = _mode == BotMode.Replay;
                if (wasRunning) Stop();

                _config = newConfig;
                _signalGenerator = new SignalGenerator(_config.ToSignalConfig());
                _positionManager = new PositionManager(_config.ToPositionConfig());
                _positionManager.Capital = _config.InitialCapital;
                _orderBook = new L2OrderBook(_config.Symbol, _config.TickSize);

                Log("INFO", $"Configuration updated: threshold={newConfig.ImbalanceThreshold}, agreement={newConfig.RequireAgreement}");
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Load data file for replay
        /// </summary>
        public void LoadData(string filePath)
        {
            lock (_lock)
            {
                if (_mode == BotMode.Replay) Stop();

                Log("INFO", $"Loading data from {filePath}...");
                _replayEngine = new ReplayEngine(new ReplayConfig
                {
                    Symbol = _config.Symbol,
                    TickSize = _config.TickSize,
                    SpeedMode = ReplaySpeed.MaxSpeed,
                    DetectGaps = true
                });
                _replayEngine.OnEvent += HandleReplayEvent;

                _replayEngine.LoadFromFile(filePath);
                Log("INFO", $"Loaded {_replayEngine.TotalEvents:N0} events");

                Reset();
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Reset bot state
        /// </summary>
        public void Reset()
        {
            lock (_lock)
            {
                _replayEngine.Reset();
                _positionManager.Reset();
                _positionManager.Capital = _config.InitialCapital;
                _orderBook = new L2OrderBook(_config.Symbol, _config.TickSize);
                _currentSignal = null;
                _currentPosition = null;
                _allTrades.Clear();
                _totalSignals = 0;
                _validSignals = 0;
                _eventsProcessed = 0;
                _mode = BotMode.Stopped;

                Log("INFO", "Bot reset");
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Start continuous replay
        /// </summary>
        public void Start()
        {
            lock (_lock)
            {
                if (_mode == BotMode.Replay) return;
                if (_replayEngine.TotalEvents == 0)
                {
                    Log("ERROR", "No data loaded");
                    return;
                }

                _mode = BotMode.Replay;
                _runStartTime = DateTime.UtcNow;
                _runCts = new CancellationTokenSource();

                Log("INFO", "Bot started");
                NotifyStateChanged();

                _runTask = Task.Run(() => RunLoop(_runCts.Token));
            }
        }

        /// <summary>
        /// Pause replay
        /// </summary>
        public void Pause()
        {
            lock (_lock)
            {
                if (_mode != BotMode.Replay) return;

                _runCts?.Cancel();
                _mode = BotMode.Paused;

                Log("INFO", "Bot paused");
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Resume from pause
        /// </summary>
        public void Resume()
        {
            lock (_lock)
            {
                if (_mode != BotMode.Paused) return;

                _mode = BotMode.Replay;
                _runCts = new CancellationTokenSource();

                Log("INFO", "Bot resumed");
                NotifyStateChanged();

                _runTask = Task.Run(() => RunLoop(_runCts.Token));
            }
        }

        /// <summary>
        /// Stop replay
        /// </summary>
        public void Stop()
        {
            lock (_lock)
            {
                _runCts?.Cancel();
                _mode = BotMode.Stopped;

                Log("INFO", "Bot stopped");
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Step forward by N events
        /// </summary>
        public void Step(int count = 0)
        {
            if (count <= 0) count = _config.StepSize;

            lock (_lock)
            {
                if (_replayEngine.TotalEvents == 0) return;

                _replayEngine.Step(count);
                _eventsProcessed += count;
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Seek to specific event index
        /// </summary>
        public void SeekToIndex(int index)
        {
            lock (_lock)
            {
                _replayEngine.SeekToIndex(index);
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Seek to percentage through data
        /// </summary>
        public void SeekToPercent(double percent)
        {
            lock (_lock)
            {
                int index = (int)(_replayEngine.TotalEvents * percent);
                _replayEngine.SeekToIndex(index);
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Get current state snapshot
        /// </summary>
        public BotState GetState()
        {
            lock (_lock)
            {
                var stats = _replayEngine.Stats;
                var posStats = _positionManager.GetStats();

                var state = new BotState
                {
                    Mode = _mode,
                    IsRunning = _mode == BotMode.Replay,
                    CurrentTimestamp = stats.CurrentTimestamp,
                    CurrentEventIndex = _replayEngine.CurrentIndex,
                    TotalEvents = _replayEngine.TotalEvents,
                    Progress = stats.Progress
                };

                // Order book
                if (_orderBook != null)
                {
                    state.BestBid = _orderBook.BestBid;
                    state.BestAsk = _orderBook.BestAsk;
                    state.MidPrice = _orderBook.MidPrice;
                    state.Spread = _orderBook.Spread;

                    state.Bids = _orderBook.GetTopBids(10).Select(l => new LevelData
                    {
                        Price = l.Price,
                        Quantity = l.Quantity,
                        OrderCount = l.OrderCount
                    }).ToList();

                    state.Asks = _orderBook.GetTopAsks(10).Select(l => new LevelData
                    {
                        Price = l.Price,
                        Quantity = l.Quantity,
                        OrderCount = l.OrderCount
                    }).ToList();
                }

                // Signal
                if (_currentSignal != null)
                {
                    state.CurrentSignal = new SignalData
                    {
                        BuySideAvg5 = _currentSignal.BuySideAvg,
                        SellSideAvg5 = _currentSignal.SellSideAvg,
                        ImbalanceRatio5 = _currentSignal.ImbalanceRatio,
                        Direction5 = _currentSignal.PrimaryDirection.ToString(),
                        BuySideAvg10 = _currentSignal.BuySideAvgExtended,
                        SellSideAvg10 = _currentSignal.SellSideAvgExtended,
                        ImbalanceRatio10 = _currentSignal.ImbalanceRatioExtended,
                        Direction10 = _currentSignal.ExtendedDirection.ToString(),
                        DirectionsAgree = _currentSignal.DirectionsAgree,
                        FinalDirection = _currentSignal.Direction.ToString(),
                        Strength = _currentSignal.Strength,
                        IsValid = _currentSignal.IsValid,
                        InvalidReason = _currentSignal.InvalidReason,
                        EntryPrice = _currentSignal.EntryPrice,
                        TakeProfitPrice = _currentSignal.TakeProfitPrice,
                        StopLossPrice = _currentSignal.StopLossPrice
                    };
                }

                // Position
                _currentPosition = _positionManager.GetOpenPosition(_config.Symbol);
                if (_currentPosition != null)
                {
                    long currentTime = stats.CurrentTimestamp > 0 ? stats.CurrentTimestamp : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    state.CurrentPosition = new PositionData
                    {
                        Id = _currentPosition.Id,
                        Side = _currentPosition.Side.ToString(),
                        Quantity = _currentPosition.Quantity,
                        EntryPrice = _currentPosition.EntryPrice,
                        CurrentPrice = _orderBook?.MidPrice ?? 0,
                        TakeProfitPrice = _currentPosition.TakeProfitPrice,
                        StopLossPrice = _currentPosition.StopLossPrice,
                        UnrealizedPnL = _currentPosition.UnrealizedPnL,
                        EntryTimestamp = _currentPosition.EntryTimestampMs,
                        TimeoutTimestamp = _currentPosition.TimeoutTimestampMs,
                        HoldTimeMs = currentTime - _currentPosition.EntryTimestampMs,
                        TimeToTimeoutMs = Math.Max(0, _currentPosition.TimeoutTimestampMs - currentTime)
                    };
                }

                // Metrics
                double elapsed = (DateTime.UtcNow - _runStartTime).TotalSeconds;
                state.Metrics = new MetricsData
                {
                    TotalTrades = posStats.TotalTrades,
                    Winners = posStats.Winners,
                    Losers = posStats.Losers,
                    WinRate = posStats.WinRate,
                    TotalPnL = posStats.TotalPnL,
                    AvgPnL = posStats.AvgPnL,
                    AvgWin = posStats.AvgWin,
                    AvgLoss = posStats.AvgLoss,
                    ExpectedValue = posStats.ExpectedValue,
                    MaxDrawdown = posStats.MaxDrawdown,
                    TakeProfitCount = posStats.TakeProfitCount,
                    StopLossCount = posStats.StopLossCount,
                    TimeoutCount = posStats.TimeoutCount,
                    AvgHoldTimeMs = posStats.AvgHoldTimeMs,
                    Capital = _positionManager.Capital,
                    TotalSignals = _totalSignals,
                    ValidSignals = _validSignals,
                    EventsPerSecond = elapsed > 0 ? _eventsProcessed / elapsed : 0
                };

                // Recent trades
                state.RecentTrades = _allTrades.TakeLast(20).Reverse().ToList();

                // Recent logs
                state.RecentLogs = _logs.TakeLast(50).Reverse().ToList();

                return state;
            }
        }

        private async Task RunLoop(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    lock (_lock)
                    {
                        if (_replayEngine.CurrentIndex >= _replayEngine.TotalEvents)
                        {
                            _mode = BotMode.Stopped;
                            Log("INFO", "Replay completed");
                            NotifyStateChanged();
                            break;
                        }

                        _replayEngine.Step(_config.StepSize);
                        _eventsProcessed += _config.StepSize;
                    }

                    NotifyStateChanged();
                    await Task.Delay(_config.ReplaySpeedMs, ct);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on stop/pause
            }
            catch (Exception ex)
            {
                Log("ERROR", $"Run loop error: {ex.Message}");
            }
        }

        private void HandleReplayEvent(object sender, ReplayEventArgs e)
        {
            _orderBook = e.CurrentBook;

            // Update positions
            _positionManager.UpdatePositions(_orderBook, e.Event.TimestampMs);

            // Generate signal if no open position
            if (!_positionManager.HasOpenPosition(_config.Symbol))
            {
                _currentSignal = _signalGenerator.Calculate(_orderBook, _config.TickSize);
                _totalSignals++;

                if (_currentSignal.IsValid)
                {
                    _validSignals++;

                    var position = _positionManager.OpenPosition(_currentSignal, _config.TickSize);
                    if (position != null)
                    {
                        _currentPosition = position;
                        Log("TRADE", $"ENTRY {position.Side} {position.Quantity:F4}@{position.EntryPrice:F4}");
                    }
                }
            }
            else
            {
                _currentPosition = _positionManager.GetOpenPosition(_config.Symbol);
                if (_currentPosition != null)
                    _currentPosition.UpdateUnrealizedPnL(_orderBook.MidPrice);
            }
        }

        private void HandlePositionClosed(object sender, PositionEventArgs e)
        {
            var p = e.Position;
            _allTrades.Add(new TradeData
            {
                Id = p.Id,
                EntryTimestamp = p.EntryTimestampMs,
                ExitTimestamp = p.ExitTimestampMs ?? 0,
                Side = p.Side.ToString(),
                Quantity = p.Quantity,
                EntryPrice = p.EntryPrice,
                ExitPrice = p.ExitPrice ?? 0,
                PnL = p.RealizedPnL,
                HoldTimeMs = p.HoldTimeMs,
                CloseReason = p.CloseReason?.ToString() ?? ""
            });

            string result = p.RealizedPnL >= 0 ? "WIN" : "LOSS";
            Log("TRADE", $"EXIT {p.CloseReason}: {result} {p.RealizedPnL:+0.0000;-0.0000}");

            _currentPosition = null;
        }

        private void Log(string level, string message)
        {
            var entry = new LogEntry
            {
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Level = level,
                Message = message
            };

            lock (_lock)
            {
                _logs.Add(entry);
                if (_logs.Count > 1000)
                    _logs.RemoveRange(0, 500);
            }

            OnLog?.Invoke(this, entry);
        }

        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke(this, new StateChangedEventArgs(GetState()));
        }
    }
}
