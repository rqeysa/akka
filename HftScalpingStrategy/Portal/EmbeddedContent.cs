// Embedded Content - HTML/CSS/JS for the portal dashboard
// This allows the portal to work without external static files

namespace HftScalpingStrategy.Portal
{
    public static class EmbeddedContent
    {
        public static string IndexHtml = @"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>HFT Scalping Strategy - Control Portal</title>
    <link rel=""stylesheet"" href=""/style.css"">
</head>
<body>
    <div class=""container"">
        <header>
            <h1>🎯 HFT Scalping Strategy</h1>
            <div class=""status"">
                <span id=""status-mode"" class=""badge"">STOPPED</span>
                <span id=""status-connection"" class=""badge badge-warning"">Connecting...</span>
            </div>
        </header>

        <div class=""main-grid"">
            <!-- Left Panel: Controls -->
            <div class=""panel controls-panel"">
                <h2>⚙️ Controls</h2>

                <div class=""control-group"">
                    <label>Data File</label>
                    <select id=""data-file"">
                        <option value="""">Select a file...</option>
                    </select>
                    <button id=""btn-load"" class=""btn"">Load</button>
                </div>

                <div class=""control-group"">
                    <label>Playback</label>
                    <div class=""btn-group"">
                        <button id=""btn-start"" class=""btn btn-success"">▶ Start</button>
                        <button id=""btn-pause"" class=""btn btn-warning"">⏸ Pause</button>
                        <button id=""btn-stop"" class=""btn btn-danger"">⏹ Stop</button>
                        <button id=""btn-reset"" class=""btn"">↺ Reset</button>
                    </div>
                </div>

                <div class=""control-group"">
                    <label>Step Controls</label>
                    <div class=""btn-group"">
                        <button id=""btn-step-1"" class=""btn btn-sm"">+1</button>
                        <button id=""btn-step-10"" class=""btn btn-sm"">+10</button>
                        <button id=""btn-step-100"" class=""btn btn-sm"">+100</button>
                        <button id=""btn-step-1000"" class=""btn btn-sm"">+1000</button>
                    </div>
                </div>

                <div class=""control-group"">
                    <label>Progress: <span id=""progress-text"">0%</span></label>
                    <input type=""range"" id=""progress-slider"" min=""0"" max=""100"" value=""0"">
                    <div class=""progress-info"">
                        <span>Event: <span id=""current-event"">0</span> / <span id=""total-events"">0</span></span>
                    </div>
                </div>

                <div class=""control-group"">
                    <label>Replay Speed (ms)</label>
                    <input type=""number"" id=""replay-speed"" value=""100"" min=""1"" max=""1000"">
                </div>

                <hr>

                <h3>📊 Signal Parameters</h3>

                <div class=""control-group"">
                    <label>Imbalance Threshold</label>
                    <input type=""range"" id=""threshold"" min=""50"" max=""90"" value=""60"">
                    <span id=""threshold-value"">60%</span>
                </div>

                <div class=""control-group"">
                    <label>Top Levels</label>
                    <select id=""top-levels"">
                        <option value=""3"">3</option>
                        <option value=""5"" selected>5</option>
                        <option value=""7"">7</option>
                        <option value=""10"">10</option>
                    </select>
                </div>

                <div class=""control-group"">
                    <label>
                        <input type=""checkbox"" id=""require-agreement""> Require 5/10 Agreement
                    </label>
                </div>

                <div class=""control-group"">
                    <label>
                        <input type=""checkbox"" id=""use-extended"" checked> Use Extended (10) Levels
                    </label>
                </div>

                <hr>

                <h3>💰 Position Settings</h3>

                <div class=""control-group"">
                    <label>Position Size</label>
                    <input type=""number"" id=""position-size"" value=""1"" min=""0.01"" step=""0.01"">
                </div>

                <div class=""control-group"">
                    <label>Initial Capital</label>
                    <input type=""number"" id=""initial-capital"" value=""100000"" min=""1000"" step=""1000"">
                </div>

                <button id=""btn-apply-config"" class=""btn btn-primary"" style=""width: 100%; margin-top: 10px;"">Apply Configuration</button>
            </div>

            <!-- Center Panel: Order Book & Signal -->
            <div class=""panel orderbook-panel"">
                <h2>📖 Order Book</h2>

                <div class=""market-info"">
                    <div class=""info-item"">
                        <span class=""label"">Best Bid</span>
                        <span id=""best-bid"" class=""value bid"">-</span>
                    </div>
                    <div class=""info-item"">
                        <span class=""label"">Spread</span>
                        <span id=""spread"" class=""value"">-</span>
                    </div>
                    <div class=""info-item"">
                        <span class=""label"">Best Ask</span>
                        <span id=""best-ask"" class=""value ask"">-</span>
                    </div>
                </div>

                <div class=""orderbook-container"">
                    <div class=""orderbook-side bids"">
                        <div class=""orderbook-header"">
                            <span>Orders</span>
                            <span>Qty</span>
                            <span>Bid Price</span>
                        </div>
                        <div id=""bids-list"" class=""orderbook-levels""></div>
                    </div>
                    <div class=""orderbook-side asks"">
                        <div class=""orderbook-header"">
                            <span>Ask Price</span>
                            <span>Qty</span>
                            <span>Orders</span>
                        </div>
                        <div id=""asks-list"" class=""orderbook-levels""></div>
                    </div>
                </div>

                <h3>📡 Current Signal</h3>
                <div class=""signal-display"">
                    <div class=""signal-row"">
                        <div class=""signal-item"">
                            <span class=""label"">Top 5 Buy Avg</span>
                            <span id=""buy-avg-5"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Top 5 Sell Avg</span>
                            <span id=""sell-avg-5"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Imbalance</span>
                            <span id=""imbalance-5"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Direction</span>
                            <span id=""direction-5"" class=""value"">-</span>
                        </div>
                    </div>
                    <div class=""signal-row"">
                        <div class=""signal-item"">
                            <span class=""label"">Top 10 Buy Avg</span>
                            <span id=""buy-avg-10"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Top 10 Sell Avg</span>
                            <span id=""sell-avg-10"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Imbalance</span>
                            <span id=""imbalance-10"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Direction</span>
                            <span id=""direction-10"" class=""value"">-</span>
                        </div>
                    </div>
                    <div class=""signal-summary"">
                        <div class=""signal-item large"">
                            <span class=""label"">Final Signal</span>
                            <span id=""final-signal"" class=""value signal-none"">NONE</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Strength</span>
                            <span id=""signal-strength"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Agreement</span>
                            <span id=""signal-agreement"" class=""value"">-</span>
                        </div>
                        <div class=""signal-item"">
                            <span class=""label"">Valid</span>
                            <span id=""signal-valid"" class=""value"">-</span>
                        </div>
                    </div>
                </div>
            </div>

            <!-- Right Panel: Position & Metrics -->
            <div class=""panel metrics-panel"">
                <h2>📈 Current Position</h2>
                <div id=""position-display"" class=""position-card no-position"">
                    <div class=""no-position-text"">No Open Position</div>
                    <div class=""position-details"" style=""display: none;"">
                        <div class=""position-header"">
                            <span id=""pos-side"" class=""position-side"">-</span>
                            <span id=""pos-qty"" class=""position-qty"">-</span>
                        </div>
                        <div class=""position-info"">
                            <div><span>Entry:</span> <span id=""pos-entry"">-</span></div>
                            <div><span>Current:</span> <span id=""pos-current"">-</span></div>
                            <div><span>TP:</span> <span id=""pos-tp"" class=""tp"">-</span></div>
                            <div><span>SL:</span> <span id=""pos-sl"" class=""sl"">-</span></div>
                        </div>
                        <div class=""position-pnl"">
                            <span>Unrealized P&L:</span>
                            <span id=""pos-pnl"" class=""pnl"">-</span>
                        </div>
                        <div class=""position-timer"">
                            <div class=""timer-bar"">
                                <div id=""timer-fill"" class=""timer-fill""></div>
                            </div>
                            <span id=""pos-timeout"">-</span>
                        </div>
                    </div>
                </div>

                <h2>📊 Performance Metrics</h2>
                <div class=""metrics-grid"">
                    <div class=""metric"">
                        <span class=""metric-label"">Total Trades</span>
                        <span id=""metric-trades"" class=""metric-value"">0</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Win Rate</span>
                        <span id=""metric-winrate"" class=""metric-value"">0%</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Total P&L</span>
                        <span id=""metric-pnl"" class=""metric-value"">0.00</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Expected Value</span>
                        <span id=""metric-ev"" class=""metric-value"">0.00</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Capital</span>
                        <span id=""metric-capital"" class=""metric-value"">100,000</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Max Drawdown</span>
                        <span id=""metric-dd"" class=""metric-value"">0.00</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Avg Hold Time</span>
                        <span id=""metric-hold"" class=""metric-value"">0 ms</span>
                    </div>
                    <div class=""metric"">
                        <span class=""metric-label"">Events/sec</span>
                        <span id=""metric-rate"" class=""metric-value"">0</span>
                    </div>
                </div>

                <div class=""exit-breakdown"">
                    <h3>Exit Breakdown</h3>
                    <div class=""exit-bars"">
                        <div class=""exit-bar"">
                            <span class=""exit-label"">Take Profit</span>
                            <div class=""bar-container""><div id=""bar-tp"" class=""bar tp""></div></div>
                            <span id=""count-tp"" class=""exit-count"">0</span>
                        </div>
                        <div class=""exit-bar"">
                            <span class=""exit-label"">Stop Loss</span>
                            <div class=""bar-container""><div id=""bar-sl"" class=""bar sl""></div></div>
                            <span id=""count-sl"" class=""exit-count"">0</span>
                        </div>
                        <div class=""exit-bar"">
                            <span class=""exit-label"">Timeout</span>
                            <div class=""bar-container""><div id=""bar-to"" class=""bar to""></div></div>
                            <span id=""count-to"" class=""exit-count"">0</span>
                        </div>
                    </div>
                </div>
            </div>
        </div>

        <!-- Bottom: Trade History & Logs -->
        <div class=""bottom-panels"">
            <div class=""panel trades-panel"">
                <h2>📜 Recent Trades</h2>
                <table class=""trades-table"">
                    <thead>
                        <tr>
                            <th>Time</th>
                            <th>Side</th>
                            <th>Qty</th>
                            <th>Entry</th>
                            <th>Exit</th>
                            <th>P&L</th>
                            <th>Hold</th>
                            <th>Reason</th>
                        </tr>
                    </thead>
                    <tbody id=""trades-body""></tbody>
                </table>
            </div>

            <div class=""panel logs-panel"">
                <h2>📋 Activity Log</h2>
                <div id=""logs-container"" class=""logs-container""></div>
            </div>
        </div>
    </div>

    <script src=""/app.js""></script>
</body>
</html>";

        public static string StyleCss = @"
* {
    margin: 0;
    padding: 0;
    box-sizing: border-box;
}

body {
    font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
    background: #1a1a2e;
    color: #eee;
    min-height: 100vh;
}

.container {
    max-width: 1800px;
    margin: 0 auto;
    padding: 10px;
}

header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding: 15px 20px;
    background: #16213e;
    border-radius: 10px;
    margin-bottom: 10px;
}

header h1 {
    font-size: 1.5em;
    color: #00d4ff;
}

.status {
    display: flex;
    gap: 10px;
}

.badge {
    padding: 5px 15px;
    border-radius: 20px;
    font-size: 0.9em;
    font-weight: bold;
}

.badge { background: #444; }
.badge-success { background: #00c853; color: #000; }
.badge-warning { background: #ff9800; color: #000; }
.badge-danger { background: #ff1744; color: #fff; }
.badge-info { background: #00b0ff; color: #000; }

.main-grid {
    display: grid;
    grid-template-columns: 280px 1fr 350px;
    gap: 10px;
    margin-bottom: 10px;
}

.panel {
    background: #16213e;
    border-radius: 10px;
    padding: 15px;
}

.panel h2 {
    font-size: 1.1em;
    margin-bottom: 15px;
    color: #00d4ff;
    border-bottom: 1px solid #333;
    padding-bottom: 10px;
}

.panel h3 {
    font-size: 0.95em;
    margin: 15px 0 10px;
    color: #888;
}

hr {
    border: none;
    border-top: 1px solid #333;
    margin: 15px 0;
}

/* Controls */
.control-group {
    margin-bottom: 12px;
}

.control-group label {
    display: block;
    font-size: 0.85em;
    color: #888;
    margin-bottom: 5px;
}

.control-group input[type=""number""],
.control-group select {
    width: 100%;
    padding: 8px;
    background: #0f0f23;
    border: 1px solid #333;
    border-radius: 5px;
    color: #fff;
}

.control-group input[type=""range""] {
    width: 100%;
}

.control-group input[type=""checkbox""] {
    margin-right: 8px;
}

.btn {
    padding: 8px 15px;
    border: none;
    border-radius: 5px;
    cursor: pointer;
    font-size: 0.9em;
    transition: all 0.2s;
}

.btn:hover { opacity: 0.8; }
.btn { background: #333; color: #fff; }
.btn-primary { background: #00b0ff; color: #000; }
.btn-success { background: #00c853; color: #000; }
.btn-warning { background: #ff9800; color: #000; }
.btn-danger { background: #ff1744; color: #fff; }
.btn-sm { padding: 5px 10px; font-size: 0.8em; }

.btn-group {
    display: flex;
    gap: 5px;
    flex-wrap: wrap;
}

/* Order Book */
.market-info {
    display: flex;
    justify-content: space-between;
    margin-bottom: 15px;
    padding: 10px;
    background: #0f0f23;
    border-radius: 5px;
}

.info-item {
    text-align: center;
}

.info-item .label {
    display: block;
    font-size: 0.8em;
    color: #888;
}

.info-item .value {
    font-size: 1.2em;
    font-weight: bold;
}

.info-item .value.bid { color: #00c853; }
.info-item .value.ask { color: #ff1744; }

.orderbook-container {
    display: flex;
    gap: 10px;
}

.orderbook-side {
    flex: 1;
}

.orderbook-header {
    display: flex;
    justify-content: space-between;
    padding: 5px;
    background: #0f0f23;
    font-size: 0.75em;
    color: #888;
    border-radius: 3px 3px 0 0;
}

.orderbook-levels {
    background: #0f0f23;
    border-radius: 0 0 3px 3px;
    max-height: 250px;
    overflow-y: auto;
}

.orderbook-level {
    display: flex;
    justify-content: space-between;
    padding: 4px 5px;
    font-size: 0.85em;
    font-family: 'Consolas', monospace;
    border-bottom: 1px solid #1a1a2e;
}

.bids .orderbook-level { color: #00c853; }
.asks .orderbook-level { color: #ff1744; }

.orderbook-level:hover {
    background: #1a1a2e;
}

/* Signal Display */
.signal-display {
    background: #0f0f23;
    border-radius: 5px;
    padding: 10px;
}

.signal-row {
    display: flex;
    gap: 10px;
    margin-bottom: 10px;
}

.signal-item {
    flex: 1;
    text-align: center;
    padding: 8px;
    background: #1a1a2e;
    border-radius: 5px;
}

.signal-item.large {
    flex: 2;
}

.signal-item .label {
    display: block;
    font-size: 0.75em;
    color: #888;
    margin-bottom: 5px;
}

.signal-item .value {
    font-size: 1em;
    font-weight: bold;
}

.signal-summary {
    display: flex;
    gap: 10px;
}

.signal-buy { color: #00c853 !important; }
.signal-sell { color: #ff1744 !important; }
.signal-none { color: #888 !important; }

/* Position Display */
.position-card {
    background: #0f0f23;
    border-radius: 5px;
    padding: 15px;
    min-height: 150px;
}

.position-card.no-position {
    display: flex;
    align-items: center;
    justify-content: center;
}

.no-position-text {
    color: #666;
    font-style: italic;
}

.position-header {
    display: flex;
    justify-content: space-between;
    margin-bottom: 10px;
}

.position-side {
    font-size: 1.2em;
    font-weight: bold;
    padding: 5px 15px;
    border-radius: 5px;
}

.position-side.long { background: #00c853; color: #000; }
.position-side.short { background: #ff1744; color: #fff; }

.position-qty {
    font-size: 1.2em;
}

.position-info {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 5px;
    font-size: 0.9em;
    margin-bottom: 10px;
}

.position-info div {
    display: flex;
    justify-content: space-between;
}

.position-info .tp { color: #00c853; }
.position-info .sl { color: #ff1744; }

.position-pnl {
    display: flex;
    justify-content: space-between;
    font-size: 1.1em;
    margin-bottom: 10px;
}

.position-pnl .pnl {
    font-weight: bold;
}

.pnl.positive { color: #00c853; }
.pnl.negative { color: #ff1744; }

.position-timer {
    display: flex;
    align-items: center;
    gap: 10px;
}

.timer-bar {
    flex: 1;
    height: 8px;
    background: #333;
    border-radius: 4px;
    overflow: hidden;
}

.timer-fill {
    height: 100%;
    background: linear-gradient(90deg, #00c853, #ff9800, #ff1744);
    transition: width 0.1s;
}

/* Metrics */
.metrics-grid {
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 10px;
}

.metric {
    background: #0f0f23;
    padding: 12px;
    border-radius: 5px;
    text-align: center;
}

.metric-label {
    display: block;
    font-size: 0.75em;
    color: #888;
    margin-bottom: 5px;
}

.metric-value {
    font-size: 1.2em;
    font-weight: bold;
}

.metric-value.positive { color: #00c853; }
.metric-value.negative { color: #ff1744; }

/* Exit Breakdown */
.exit-breakdown {
    margin-top: 15px;
}

.exit-bars {
    display: flex;
    flex-direction: column;
    gap: 8px;
}

.exit-bar {
    display: flex;
    align-items: center;
    gap: 10px;
}

.exit-label {
    width: 80px;
    font-size: 0.8em;
    color: #888;
}

.bar-container {
    flex: 1;
    height: 12px;
    background: #0f0f23;
    border-radius: 6px;
    overflow: hidden;
}

.bar {
    height: 100%;
    transition: width 0.3s;
}

.bar.tp { background: #00c853; }
.bar.sl { background: #ff1744; }
.bar.to { background: #ff9800; }

.exit-count {
    width: 30px;
    text-align: right;
    font-size: 0.9em;
}

/* Bottom Panels */
.bottom-panels {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 10px;
}

/* Trades Table */
.trades-table {
    width: 100%;
    border-collapse: collapse;
    font-size: 0.85em;
}

.trades-table th,
.trades-table td {
    padding: 8px;
    text-align: left;
    border-bottom: 1px solid #333;
}

.trades-table th {
    background: #0f0f23;
    color: #888;
    font-weight: normal;
}

.trades-table tr:hover {
    background: #0f0f23;
}

.trades-table .win { color: #00c853; }
.trades-table .loss { color: #ff1744; }

/* Logs */
.logs-container {
    background: #0f0f23;
    border-radius: 5px;
    padding: 10px;
    max-height: 300px;
    overflow-y: auto;
    font-family: 'Consolas', monospace;
    font-size: 0.8em;
}

.log-entry {
    padding: 3px 0;
    border-bottom: 1px solid #1a1a2e;
}

.log-entry.INFO { color: #00b0ff; }
.log-entry.TRADE { color: #00c853; }
.log-entry.ERROR { color: #ff1744; }
.log-entry.WARN { color: #ff9800; }

.log-time {
    color: #666;
    margin-right: 10px;
}

/* Responsive */
@media (max-width: 1400px) {
    .main-grid {
        grid-template-columns: 250px 1fr 300px;
    }
}

@media (max-width: 1100px) {
    .main-grid {
        grid-template-columns: 1fr 1fr;
    }
    .controls-panel {
        grid-column: 1 / -1;
    }
    .bottom-panels {
        grid-template-columns: 1fr;
    }
}

@media (max-width: 768px) {
    .main-grid {
        grid-template-columns: 1fr;
    }
}";

        public static string AppJs = @"
// HFT Scalping Strategy - Portal Application

class BotPortal {
    constructor() {
        this.state = null;
        this.eventSource = null;
        this.connected = false;

        this.initEventListeners();
        this.connect();
        this.loadFiles();
    }

    initEventListeners() {
        // Control buttons
        document.getElementById('btn-load').onclick = () => this.loadData();
        document.getElementById('btn-start').onclick = () => this.apiCall('/api/start');
        document.getElementById('btn-pause').onclick = () => this.apiCall('/api/pause');
        document.getElementById('btn-stop').onclick = () => this.apiCall('/api/stop');
        document.getElementById('btn-reset').onclick = () => this.apiCall('/api/reset');

        // Step buttons
        document.getElementById('btn-step-1').onclick = () => this.step(1);
        document.getElementById('btn-step-10').onclick = () => this.step(10);
        document.getElementById('btn-step-100').onclick = () => this.step(100);
        document.getElementById('btn-step-1000').onclick = () => this.step(1000);

        // Progress slider
        document.getElementById('progress-slider').oninput = (e) => {
            this.seek(e.target.value / 100);
        };

        // Threshold slider
        document.getElementById('threshold').oninput = (e) => {
            document.getElementById('threshold-value').textContent = e.target.value + '%';
        };

        // Apply config
        document.getElementById('btn-apply-config').onclick = () => this.applyConfig();
    }

    connect() {
        this.eventSource = new EventSource('/events');

        this.eventSource.onopen = () => {
            this.connected = true;
            document.getElementById('status-connection').textContent = 'Connected';
            document.getElementById('status-connection').className = 'badge badge-success';
        };

        this.eventSource.onerror = () => {
            this.connected = false;
            document.getElementById('status-connection').textContent = 'Disconnected';
            document.getElementById('status-connection').className = 'badge badge-danger';

            // Retry connection
            setTimeout(() => this.connect(), 3000);
        };

        this.eventSource.addEventListener('state', (e) => {
            this.state = JSON.parse(e.data);
            this.updateUI();
        });

        this.eventSource.addEventListener('log', (e) => {
            const log = JSON.parse(e.data);
            this.addLog(log);
        });
    }

    async apiCall(endpoint, data = null) {
        try {
            const options = {
                method: data ? 'POST' : 'POST',
                headers: { 'Content-Type': 'application/json' }
            };
            if (data) options.body = JSON.stringify(data);

            const response = await fetch(endpoint, options);
            return await response.json();
        } catch (err) {
            console.error('API call failed:', err);
        }
    }

    async loadFiles() {
        try {
            const response = await fetch('/api/files');
            const data = await response.json();

            const select = document.getElementById('data-file');
            select.innerHTML = '<option value="""">Select a file...</option>';

            if (data.files) {
                data.files.forEach(file => {
                    const option = document.createElement('option');
                    option.value = data.directory + '/' + file;
                    option.textContent = file;
                    select.appendChild(option);
                });
            }
        } catch (err) {
            console.error('Failed to load files:', err);
        }
    }

    async loadData() {
        const path = document.getElementById('data-file').value;
        if (!path) return alert('Please select a data file');

        await this.apiCall('/api/load', { path });
    }

    async step(count) {
        await this.apiCall('/api/step', { count });
    }

    async seek(percent) {
        await this.apiCall('/api/seek', { percent });
    }

    async applyConfig() {
        const config = {
            imbalanceThreshold: parseFloat(document.getElementById('threshold').value) / 100,
            topLevels: parseInt(document.getElementById('top-levels').value),
            requireAgreement: document.getElementById('require-agreement').checked,
            useExtendedLevels: document.getElementById('use-extended').checked,
            positionSize: parseFloat(document.getElementById('position-size').value),
            initialCapital: parseFloat(document.getElementById('initial-capital').value),
            replaySpeedMs: parseInt(document.getElementById('replay-speed').value)
        };

        await this.apiCall('/api/config', config);
    }

    updateUI() {
        if (!this.state) return;

        // Status
        const modeEl = document.getElementById('status-mode');
        modeEl.textContent = this.state.mode;
        modeEl.className = 'badge ' + (
            this.state.mode === 'Replay' ? 'badge-success' :
            this.state.mode === 'Paused' ? 'badge-warning' : ''
        );

        // Progress
        const progress = (this.state.progress * 100).toFixed(1);
        document.getElementById('progress-text').textContent = progress + '%';
        document.getElementById('progress-slider').value = this.state.progress * 100;
        document.getElementById('current-event').textContent = this.state.currentEventIndex.toLocaleString();
        document.getElementById('total-events').textContent = this.state.totalEvents.toLocaleString();

        // Market info
        document.getElementById('best-bid').textContent = this.formatPrice(this.state.bestBid);
        document.getElementById('best-ask').textContent = this.formatPrice(this.state.bestAsk);
        document.getElementById('spread').textContent = this.formatPrice(this.state.spread);

        // Order book
        this.updateOrderBook();

        // Signal
        this.updateSignal();

        // Position
        this.updatePosition();

        // Metrics
        this.updateMetrics();

        // Trades
        this.updateTrades();
    }

    updateOrderBook() {
        const bidsEl = document.getElementById('bids-list');
        const asksEl = document.getElementById('asks-list');

        bidsEl.innerHTML = '';
        asksEl.innerHTML = '';

        if (this.state.bids) {
            this.state.bids.forEach(level => {
                bidsEl.innerHTML += `<div class=""orderbook-level"">
                    <span>${level.orderCount}</span>
                    <span>${this.formatQty(level.quantity)}</span>
                    <span>${this.formatPrice(level.price)}</span>
                </div>`;
            });
        }

        if (this.state.asks) {
            this.state.asks.forEach(level => {
                asksEl.innerHTML += `<div class=""orderbook-level"">
                    <span>${this.formatPrice(level.price)}</span>
                    <span>${this.formatQty(level.quantity)}</span>
                    <span>${level.orderCount}</span>
                </div>`;
            });
        }
    }

    updateSignal() {
        const signal = this.state.currentSignal;
        if (!signal) return;

        document.getElementById('buy-avg-5').textContent = this.formatQty(signal.buySideAvg5);
        document.getElementById('sell-avg-5').textContent = this.formatQty(signal.sellSideAvg5);
        document.getElementById('imbalance-5').textContent = (signal.imbalanceRatio5 * 100).toFixed(1) + '%';
        document.getElementById('direction-5').textContent = signal.direction5;
        document.getElementById('direction-5').className = 'value signal-' + signal.direction5.toLowerCase();

        document.getElementById('buy-avg-10').textContent = this.formatQty(signal.buySideAvg10);
        document.getElementById('sell-avg-10').textContent = this.formatQty(signal.sellSideAvg10);
        document.getElementById('imbalance-10').textContent = (signal.imbalanceRatio10 * 100).toFixed(1) + '%';
        document.getElementById('direction-10').textContent = signal.direction10;
        document.getElementById('direction-10').className = 'value signal-' + signal.direction10.toLowerCase();

        document.getElementById('final-signal').textContent = signal.finalDirection;
        document.getElementById('final-signal').className = 'value signal-' + signal.finalDirection.toLowerCase();
        document.getElementById('signal-strength').textContent = (signal.strength * 100).toFixed(0) + '%';
        document.getElementById('signal-agreement').textContent = signal.directionsAgree ? 'Yes' : 'No';
        document.getElementById('signal-valid').textContent = signal.isValid ? 'Yes' : 'No';
    }

    updatePosition() {
        const posCard = document.getElementById('position-display');
        const pos = this.state.currentPosition;

        if (!pos) {
            posCard.classList.add('no-position');
            posCard.querySelector('.no-position-text').style.display = '';
            posCard.querySelector('.position-details').style.display = 'none';
            return;
        }

        posCard.classList.remove('no-position');
        posCard.querySelector('.no-position-text').style.display = 'none';
        posCard.querySelector('.position-details').style.display = '';

        const sideEl = document.getElementById('pos-side');
        sideEl.textContent = pos.side;
        sideEl.className = 'position-side ' + pos.side.toLowerCase();

        document.getElementById('pos-qty').textContent = this.formatQty(pos.quantity);
        document.getElementById('pos-entry').textContent = this.formatPrice(pos.entryPrice);
        document.getElementById('pos-current').textContent = this.formatPrice(pos.currentPrice);
        document.getElementById('pos-tp').textContent = this.formatPrice(pos.takeProfitPrice);
        document.getElementById('pos-sl').textContent = this.formatPrice(pos.stopLossPrice);

        const pnlEl = document.getElementById('pos-pnl');
        pnlEl.textContent = this.formatPnL(pos.unrealizedPnL);
        pnlEl.className = 'pnl ' + (pos.unrealizedPnL >= 0 ? 'positive' : 'negative');

        // Timer
        const maxHold = 5000;
        const elapsed = pos.holdTimeMs;
        const remaining = pos.timeToTimeoutMs;
        const percent = Math.min(100, (elapsed / maxHold) * 100);

        document.getElementById('timer-fill').style.width = percent + '%';
        document.getElementById('pos-timeout').textContent = remaining + 'ms';
    }

    updateMetrics() {
        const m = this.state.metrics;
        if (!m) return;

        document.getElementById('metric-trades').textContent = m.totalTrades;
        document.getElementById('metric-winrate').textContent = (m.winRate * 100).toFixed(1) + '%';

        const pnlEl = document.getElementById('metric-pnl');
        pnlEl.textContent = this.formatPnL(m.totalPnL);
        pnlEl.className = 'metric-value ' + (m.totalPnL >= 0 ? 'positive' : 'negative');

        document.getElementById('metric-ev').textContent = this.formatPnL(m.expectedValue);
        document.getElementById('metric-capital').textContent = m.capital.toLocaleString(undefined, {minimumFractionDigits: 2, maximumFractionDigits: 2});
        document.getElementById('metric-dd').textContent = this.formatPnL(m.maxDrawdown);
        document.getElementById('metric-hold').textContent = m.avgHoldTimeMs.toFixed(0) + ' ms';
        document.getElementById('metric-rate').textContent = m.eventsPerSecond.toFixed(0);

        // Exit breakdown
        const total = m.takeProfitCount + m.stopLossCount + m.timeoutCount || 1;
        document.getElementById('bar-tp').style.width = (m.takeProfitCount / total * 100) + '%';
        document.getElementById('bar-sl').style.width = (m.stopLossCount / total * 100) + '%';
        document.getElementById('bar-to').style.width = (m.timeoutCount / total * 100) + '%';
        document.getElementById('count-tp').textContent = m.takeProfitCount;
        document.getElementById('count-sl').textContent = m.stopLossCount;
        document.getElementById('count-to').textContent = m.timeoutCount;
    }

    updateTrades() {
        const tbody = document.getElementById('trades-body');
        tbody.innerHTML = '';

        if (!this.state.recentTrades) return;

        this.state.recentTrades.slice(0, 15).forEach(trade => {
            const cls = trade.pnL >= 0 ? 'win' : 'loss';
            tbody.innerHTML += `<tr class=""${cls}"">
                <td>${this.formatTime(trade.entryTimestamp)}</td>
                <td>${trade.side}</td>
                <td>${this.formatQty(trade.quantity)}</td>
                <td>${this.formatPrice(trade.entryPrice)}</td>
                <td>${this.formatPrice(trade.exitPrice)}</td>
                <td>${this.formatPnL(trade.pnL)}</td>
                <td>${trade.holdTimeMs}ms</td>
                <td>${trade.closeReason}</td>
            </tr>`;
        });
    }

    addLog(log) {
        const container = document.getElementById('logs-container');
        const time = this.formatTime(log.timestamp);
        const entry = document.createElement('div');
        entry.className = 'log-entry ' + log.level;
        entry.innerHTML = `<span class=""log-time"">${time}</span>[${log.level}] ${log.message}`;
        container.insertBefore(entry, container.firstChild);

        // Keep only last 100 logs
        while (container.children.length > 100) {
            container.removeChild(container.lastChild);
        }
    }

    formatPrice(price) {
        if (price == null) return '-';
        return price.toFixed(4);
    }

    formatQty(qty) {
        if (qty == null) return '-';
        return qty.toFixed(2);
    }

    formatPnL(pnl) {
        if (pnl == null) return '-';
        const sign = pnl >= 0 ? '+' : '';
        return sign + pnl.toFixed(4);
    }

    formatTime(timestamp) {
        if (!timestamp) return '-';
        const date = new Date(timestamp);
        return date.toLocaleTimeString();
    }
}

// Initialize
document.addEventListener('DOMContentLoaded', () => {
    window.portal = new BotPortal();
});";
    }
}
