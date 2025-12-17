// Event-Driven Replay Engine
// Replays historical L2 data with precise timing and gap detection

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HftScalpingStrategy.Data
{
    /// <summary>
    /// Replay speed mode
    /// </summary>
    public enum ReplaySpeed
    {
        /// <summary>Real-time replay (1x speed)</summary>
        RealTime,
        /// <summary>As fast as possible</summary>
        MaxSpeed,
        /// <summary>Custom multiplier</summary>
        Custom
    }

    /// <summary>
    /// Replay engine state
    /// </summary>
    public enum ReplayState
    {
        Stopped,
        Running,
        Paused,
        Stepping,
        Finished
    }

    /// <summary>
    /// Gap detection result
    /// </summary>
    public class SequenceGap
    {
        public long ExpectedSequence { get; set; }
        public long ActualSequence { get; set; }
        public long TimestampMs { get; set; }
        public int MissedCount => (int)(ActualSequence - ExpectedSequence);

        public override string ToString() =>
            $"Gap at {TimestampMs}: expected seq {ExpectedSequence}, got {ActualSequence} (missed {MissedCount})";
    }

    /// <summary>
    /// Event args for replay events
    /// </summary>
    public class ReplayEventArgs : EventArgs
    {
        public L2Event Event { get; }
        public L2OrderBook CurrentBook { get; }
        public int EventIndex { get; }
        public int TotalEvents { get; }
        public long ReplayTimestamp { get; }

        public ReplayEventArgs(L2Event evt, L2OrderBook book, int index, int total, long replayTs)
        {
            Event = evt;
            CurrentBook = book;
            EventIndex = index;
            TotalEvents = total;
            ReplayTimestamp = replayTs;
        }
    }

    /// <summary>
    /// Gap detected event args
    /// </summary>
    public class GapDetectedEventArgs : EventArgs
    {
        public SequenceGap Gap { get; }
        public GapDetectedEventArgs(SequenceGap gap) => Gap = gap;
    }

    /// <summary>
    /// Replay statistics
    /// </summary>
    public class ReplayStats
    {
        public int EventsProcessed { get; set; }
        public int TotalEvents { get; set; }
        public long StartTimestamp { get; set; }
        public long EndTimestamp { get; set; }
        public long CurrentTimestamp { get; set; }
        public int SequenceGapsDetected { get; set; }
        public List<SequenceGap> Gaps { get; set; } = new List<SequenceGap>();
        public double ProcessingRate { get; set; } // Events per second
        public long WallClockElapsedMs { get; set; }

        public double Progress => TotalEvents > 0 ? (double)EventsProcessed / TotalEvents : 0;
        public TimeSpan DataDuration => TimeSpan.FromMilliseconds(EndTimestamp - StartTimestamp);
        public TimeSpan DataElapsed => TimeSpan.FromMilliseconds(CurrentTimestamp - StartTimestamp);
    }

    /// <summary>
    /// Configuration for replay engine
    /// </summary>
    public class ReplayConfig
    {
        /// <summary>Symbol to replay</summary>
        public string Symbol { get; set; }

        /// <summary>Tick size for order book</summary>
        public decimal TickSize { get; set; } = 0.01m;

        /// <summary>Replay speed mode</summary>
        public ReplaySpeed SpeedMode { get; set; } = ReplaySpeed.MaxSpeed;

        /// <summary>Speed multiplier (for Custom mode)</summary>
        public double SpeedMultiplier { get; set; } = 1.0;

        /// <summary>Enable sequence gap detection</summary>
        public bool DetectGaps { get; set; } = true;

        /// <summary>Pause on gap detection</summary>
        public bool PauseOnGap { get; set; } = false;

        /// <summary>Request snapshot on gap (if supported)</summary>
        public bool RequestSnapshotOnGap { get; set; } = true;

        /// <summary>Maximum gap size before forcing snapshot</summary>
        public int MaxGapBeforeSnapshot { get; set; } = 100;
    }

    /// <summary>
    /// Event-driven replay engine for L2 data
    /// </summary>
    public class ReplayEngine
    {
        private readonly ReplayConfig _config;
        private List<L2Event> _events;
        private L2OrderBook _orderBook;
        private int _currentIndex;
        private long _lastSequence;
        private bool _hasInitialSnapshot;
        private ReplayState _state;
        private ReplayStats _stats;
        private CancellationTokenSource _cts;
        private readonly object _lock = new object();
        private int _stepCount;
        private DateTime _wallClockStart;

        /// <summary>Fired for each event during replay</summary>
        public event EventHandler<ReplayEventArgs> OnEvent;

        /// <summary>Fired when sequence gap is detected</summary>
        public event EventHandler<GapDetectedEventArgs> OnGapDetected;

        /// <summary>Fired when replay state changes</summary>
        public event EventHandler<ReplayState> OnStateChanged;

        /// <summary>Fired when replay completes</summary>
        public event EventHandler<ReplayStats> OnReplayComplete;

        /// <summary>Current replay state</summary>
        public ReplayState State
        {
            get { lock (_lock) return _state; }
            private set
            {
                lock (_lock)
                {
                    if (_state != value)
                    {
                        _state = value;
                        OnStateChanged?.Invoke(this, value);
                    }
                }
            }
        }

        /// <summary>Current order book state</summary>
        public L2OrderBook CurrentBook
        {
            get { lock (_lock) return _orderBook?.Clone(); }
        }

        /// <summary>Current statistics</summary>
        public ReplayStats Stats
        {
            get
            {
                lock (_lock)
                {
                    _stats.WallClockElapsedMs = (long)(DateTime.UtcNow - _wallClockStart).TotalMilliseconds;
                    if (_stats.WallClockElapsedMs > 0)
                        _stats.ProcessingRate = _stats.EventsProcessed * 1000.0 / _stats.WallClockElapsedMs;
                    return _stats;
                }
            }
        }

        /// <summary>Current event index</summary>
        public int CurrentIndex
        {
            get { lock (_lock) return _currentIndex; }
        }

        /// <summary>Total number of events</summary>
        public int TotalEvents
        {
            get { lock (_lock) return _events?.Count ?? 0; }
        }

        public ReplayEngine(ReplayConfig config = null)
        {
            _config = config ?? new ReplayConfig();
            _state = ReplayState.Stopped;
            _stats = new ReplayStats();
        }

        /// <summary>
        /// Load events from file
        /// </summary>
        public void LoadFromFile(string filePath, L2LoadOptions options = null)
        {
            var records = L2DataLoader.LoadFile(filePath, options);
            LoadFromRecords(records);
        }

        /// <summary>
        /// Load events from records
        /// </summary>
        public void LoadFromRecords(IEnumerable<L2Record> records)
        {
            var events = L2DataLoader.RecordsToEvents(records);
            LoadEvents(events);
        }

        /// <summary>
        /// Load pre-converted events
        /// </summary>
        public void LoadEvents(List<L2Event> events)
        {
            lock (_lock)
            {
                _events = events ?? new List<L2Event>();
                Reset();

                if (_events.Count > 0)
                {
                    _stats.TotalEvents = _events.Count;
                    _stats.StartTimestamp = _events[0].TimestampMs;
                    _stats.EndTimestamp = _events[_events.Count - 1].TimestampMs;
                }
            }
        }

        /// <summary>
        /// Reset to beginning
        /// </summary>
        public void Reset()
        {
            lock (_lock)
            {
                _currentIndex = 0;
                _lastSequence = -1;
                _hasInitialSnapshot = false;
                _orderBook = new L2OrderBook(_config.Symbol ?? "UNKNOWN", _config.TickSize);
                _stats = new ReplayStats
                {
                    TotalEvents = _events?.Count ?? 0
                };
                if (_events != null && _events.Count > 0)
                {
                    _stats.StartTimestamp = _events[0].TimestampMs;
                    _stats.EndTimestamp = _events[_events.Count - 1].TimestampMs;
                }
                State = ReplayState.Stopped;
            }
        }

        /// <summary>
        /// Start continuous replay
        /// </summary>
        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                if (_state == ReplayState.Running) return;
                if (_events == null || _events.Count == 0) return;

                _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _wallClockStart = DateTime.UtcNow;
                State = ReplayState.Running;
            }

            try
            {
                await RunReplayLoopAsync(_cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Expected on stop/pause
            }
            finally
            {
                lock (_lock)
                {
                    if (_currentIndex >= _events.Count)
                    {
                        State = ReplayState.Finished;
                        OnReplayComplete?.Invoke(this, _stats);
                    }
                }
            }
        }

        /// <summary>
        /// Pause replay
        /// </summary>
        public void Pause()
        {
            lock (_lock)
            {
                if (_state == ReplayState.Running)
                {
                    _cts?.Cancel();
                    State = ReplayState.Paused;
                }
            }
        }

        /// <summary>
        /// Resume from pause
        /// </summary>
        public async Task ResumeAsync(CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                if (_state != ReplayState.Paused) return;
                _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                State = ReplayState.Running;
            }

            try
            {
                await RunReplayLoopAsync(_cts.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                lock (_lock)
                {
                    if (_currentIndex >= _events.Count)
                    {
                        State = ReplayState.Finished;
                        OnReplayComplete?.Invoke(this, _stats);
                    }
                }
            }
        }

        /// <summary>
        /// Stop replay completely
        /// </summary>
        public void Stop()
        {
            lock (_lock)
            {
                _cts?.Cancel();
                State = ReplayState.Stopped;
            }
        }

        /// <summary>
        /// Step forward by N events
        /// </summary>
        public void Step(int count = 1)
        {
            lock (_lock)
            {
                if (_events == null || _events.Count == 0) return;
                if (_currentIndex >= _events.Count) return;

                State = ReplayState.Stepping;
                _stepCount = count;

                for (int i = 0; i < count && _currentIndex < _events.Count; i++)
                {
                    ProcessEvent(_events[_currentIndex]);
                    _currentIndex++;
                }

                State = _currentIndex >= _events.Count ? ReplayState.Finished : ReplayState.Paused;

                if (_currentIndex >= _events.Count)
                {
                    OnReplayComplete?.Invoke(this, _stats);
                }
            }
        }

        /// <summary>
        /// Seek to specific event index
        /// </summary>
        public void SeekToIndex(int index)
        {
            lock (_lock)
            {
                if (_events == null || _events.Count == 0) return;
                if (index < 0 || index >= _events.Count) return;

                // Need to replay from beginning to maintain book state
                Reset();

                for (int i = 0; i <= index; i++)
                {
                    ProcessEventInternal(_events[i], emitEvent: false);
                    _currentIndex = i + 1;
                }

                _stats.EventsProcessed = _currentIndex;
                if (_currentIndex > 0)
                    _stats.CurrentTimestamp = _events[_currentIndex - 1].TimestampMs;

                State = ReplayState.Paused;
            }
        }

        /// <summary>
        /// Seek to specific timestamp
        /// </summary>
        public void SeekToTimestamp(long timestampMs)
        {
            lock (_lock)
            {
                if (_events == null || _events.Count == 0) return;

                // Find first event at or after timestamp
                int targetIndex = 0;
                for (int i = 0; i < _events.Count; i++)
                {
                    if (_events[i].TimestampMs >= timestampMs)
                    {
                        targetIndex = i;
                        break;
                    }
                    targetIndex = i;
                }

                SeekToIndex(targetIndex);
            }
        }

        private async Task RunReplayLoopAsync(CancellationToken ct)
        {
            long lastEventTime = 0;
            DateTime lastWallTime = DateTime.UtcNow;

            while (!ct.IsCancellationRequested)
            {
                L2Event evt;
                lock (_lock)
                {
                    if (_currentIndex >= _events.Count)
                        break;

                    evt = _events[_currentIndex];
                }

                // Handle timing for real-time replay
                if (_config.SpeedMode == ReplaySpeed.RealTime ||
                    _config.SpeedMode == ReplaySpeed.Custom)
                {
                    if (lastEventTime > 0)
                    {
                        long timeDelta = evt.TimestampMs - lastEventTime;
                        if (timeDelta > 0)
                        {
                            double adjustedDelay = timeDelta;
                            if (_config.SpeedMode == ReplaySpeed.Custom && _config.SpeedMultiplier > 0)
                                adjustedDelay = timeDelta / _config.SpeedMultiplier;

                            if (adjustedDelay > 1)
                            {
                                await Task.Delay((int)Math.Min(adjustedDelay, 1000), ct);
                            }
                        }
                    }
                    lastEventTime = evt.TimestampMs;
                }

                lock (_lock)
                {
                    ProcessEvent(evt);
                    _currentIndex++;
                }
            }
        }

        private void ProcessEvent(L2Event evt)
        {
            ProcessEventInternal(evt, emitEvent: true);
        }

        private void ProcessEventInternal(L2Event evt, bool emitEvent)
        {
            // Gap detection
            if (_config.DetectGaps && _lastSequence >= 0 && !evt.IsSnapshot)
            {
                if (evt.Sequence != _lastSequence + 1)
                {
                    var gap = new SequenceGap
                    {
                        ExpectedSequence = _lastSequence + 1,
                        ActualSequence = evt.Sequence,
                        TimestampMs = evt.TimestampMs
                    };

                    _stats.SequenceGapsDetected++;
                    _stats.Gaps.Add(gap);

                    if (emitEvent)
                        OnGapDetected?.Invoke(this, new GapDetectedEventArgs(gap));

                    // If gap is large and we require snapshot
                    if (_config.RequestSnapshotOnGap && gap.MissedCount > _config.MaxGapBeforeSnapshot)
                    {
                        // In real system, would request snapshot from exchange
                        // For replay, we continue but mark the issue
                        _hasInitialSnapshot = false;
                    }

                    if (_config.PauseOnGap)
                    {
                        State = ReplayState.Paused;
                        return;
                    }
                }
            }

            _lastSequence = evt.Sequence;

            // Check for initial snapshot
            if (!_hasInitialSnapshot)
            {
                if (!evt.IsSnapshot)
                {
                    // Skip deltas until we have a snapshot
                    return;
                }
                _hasInitialSnapshot = true;
            }

            // Apply to order book
            _orderBook.ApplyEvent(evt);

            // Update stats
            _stats.EventsProcessed++;
            _stats.CurrentTimestamp = evt.TimestampMs;

            // Emit event
            if (emitEvent)
            {
                OnEvent?.Invoke(this, new ReplayEventArgs(
                    evt,
                    _orderBook.Clone(),
                    _currentIndex,
                    _events.Count,
                    evt.TimestampMs
                ));
            }
        }

        /// <summary>
        /// Get event at specific index without processing
        /// </summary>
        public L2Event PeekEvent(int index)
        {
            lock (_lock)
            {
                if (_events == null || index < 0 || index >= _events.Count)
                    return null;
                return _events[index];
            }
        }
    }
}
