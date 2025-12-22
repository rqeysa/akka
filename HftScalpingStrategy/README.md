# HFT Scalping Strategy

Order book imbalance-based microstructure trading strategy implementation in C#.

## Features

- **🌐 Web Control Portal**: Full-featured dashboard to control and monitor the bot
- **Level 2 Order Book Processing**: Snapshot + incremental update handling with gap detection
- **Deterministic Signal Generation**: BUY_SIDE_AVG / SELL_SIDE_AVG from top 5 and 10 levels
- **Fixed Exit Rules**: TP = +1 tick, SL = -1 tick, Max Hold = 5 seconds (no exceptions)
- **Full Backtest Engine**: Replay historical data with comprehensive metrics
- **Interactive TUI**: Console-based debug visualization
- **No External Dependencies**: Pure .NET implementation

## Quick Start

### Prerequisites

- .NET 8.0 SDK or later

### Build

```bash
cd HftScalpingStrategy
dotnet build
```

### 🚀 Launch Web Portal (Recommended)

```bash
dotnet run -- portal
```

This opens a browser with the full control dashboard where you can:
- Load data files and start/stop/pause replay
- View real-time order book (top 10 levels)
- Monitor signal calculations (top 5 and top 10 averages)
- Track positions with live P&L and timeout countdown
- Adjust parameters in real-time
- View trade history and performance metrics

### Generate Sample Data

```bash
dotnet run -- generate -o ./SampleData --generate-count 50000
```

### Run Backtest

```bash
dotnet run -- backtest -d ./SampleData/medium_10k.csv -s BTCUSD
```

### Launch Console TUI

```bash
dotnet run -- tui -d ./SampleData/medium_10k.csv
```

## Commands

| Command | Description |
|---------|-------------|
| `portal`, `web` | 🌐 Launch web control portal (recommended) |
| `backtest` | Run backtest on historical L2 data |
| `generate` | Generate synthetic L2 data for testing |
| `tui` | Launch console TUI debugger |
| `help` | Show help message |

## Web Portal Features

The portal provides a comprehensive interface to control and monitor the trading bot:

### Controls Panel (Left)
- **Data File Selection**: Load CSV/JSONL L2 data files
- **Playback Controls**: Start, Pause, Stop, Reset
- **Step Controls**: Step through events (1, 10, 100, 1000)
- **Progress Slider**: Seek to any point in the data
- **Replay Speed**: Adjust playback speed (ms between events)
- **Signal Parameters**: Threshold, top levels, agreement filter
- **Position Settings**: Size, capital

### Order Book Panel (Center)
- **Market Info**: Best bid, ask, spread
- **Order Book Display**: Top 10 bid/ask levels with quantities
- **Signal Analysis**:
  - Top 5 and Top 10 BUY_SIDE_AVG / SELL_SIDE_AVG
  - Imbalance ratios and directions
  - Agreement status and signal validity
  - Entry, TP, SL prices

### Metrics Panel (Right)
- **Current Position**: Side, quantity, entry, TP/SL, unrealized P&L, timeout countdown
- **Performance Metrics**: Total trades, win rate, P&L, EV, max drawdown
- **Exit Breakdown**: Take profit, stop loss, timeout counts

### Bottom Panels
- **Trade History**: Recent trades with entry/exit details
- **Activity Log**: Real-time log of bot actions

## L2 Data Format Specification

### CSV Format

```csv
timestamp_ms,sequence,record_type,symbol,side,price,quantity,order_count,local_timestamp_ms
1702800000000,1,0,BTCUSD,0,49999.99,10.5,5,1702800000000
1702800000000,1,0,BTCUSD,1,50000.01,8.2,3,1702800000000
1702800000100,2,1,BTCUSD,0,49999.98,12.0,7,1702800000100
```

### Fields

| Field | Type | Description |
|-------|------|-------------|
| `timestamp_ms` | long | Exchange timestamp (Unix ms, UTC) |
| `sequence` | long | Exchange sequence number (monotonically increasing) |
| `record_type` | int | 0=Snapshot, 1=Delta, 2=Trade |
| `symbol` | string | Trading symbol (e.g., "BTCUSD") |
| `side` | int | 0=Bid, 1=Ask |
| `price` | decimal | Price level |
| `quantity` | decimal | Quantity at level (0 = remove for deltas) |
| `order_count` | int | Number of orders at level |
| `local_timestamp_ms` | long | Local receive timestamp (optional) |

### JSONL Format

```json
{"ts":1702800000000,"seq":1,"type":0,"sym":"BTCUSD","side":0,"px":49999.99,"qty":10.5,"cnt":5,"lts":1702800000000}
```

### Data Rules

1. **Snapshots**: Multiple rows with same `timestamp_ms` + `sequence` form one snapshot
2. **Deltas**: Each row is an independent update; `quantity=0` removes the level
3. **Sequence Numbers**: Must be monotonically increasing; gaps trigger warnings
4. **Initial State**: Replay requires a snapshot before deltas can be applied

## Backtest CLI Options

```
dotnet run -- backtest -d <data_file> [options]

REQUIRED:
  -d, --data <file>         Input L2 data file (CSV or JSONL)

OPTIONAL:
  -s, --symbol <sym>        Trading symbol (default: BTCUSD)
  -t, --tick <size>         Tick size (default: 0.01)
  -c, --capital <amount>    Initial capital (default: 100000)

SIGNAL PARAMETERS:
  --top-levels <n>          Levels for primary imbalance (default: 5)
  --extended-levels <n>     Levels for extended imbalance (default: 10)
  --threshold <ratio>       Imbalance threshold 0.5-1.0 (default: 0.6)
  --require-agreement       Require top5/top10 direction agreement
  --no-extended             Disable extended (10-level) analysis

POSITION PARAMETERS:
  --position-size <qty>     Fixed position size (default: 1.0)
  --use-percent             Use percentage-based sizing
  --capital-pct <pct>       Capital % per trade (default: 0.02)

COST MODEL:
  --commission <rate>       Commission rate (default: 0.0001 = 1bp)
  --slippage <ticks>        Slippage in ticks (default: 0)

DATE RANGE:
  --start <timestamp_ms>    Start timestamp filter
  --end <timestamp_ms>      End timestamp filter

OUTPUT:
  -o, --output <dir>        Output directory (default: ./backtest_output)
  -v, --verbose             Verbose logging
  --no-signal-log           Don't write signal log
  --no-trade-log            Don't write trade log
  --no-equity               Don't write equity curve
```

## TUI Controls

| Key | Action |
|-----|--------|
| `Space` | Toggle auto-play |
| `→` / `N` | Step forward |
| `←` / `P` | Step backward |
| `Home` | Go to beginning |
| `End` | Go to end |
| `R` | Reset replay |
| `1-4` | Set step size (1/10/100/1000) |
| `O` | Order book view |
| `T` | Trade history view |
| `M` | Metrics view |
| `H` / `F1` | Help |
| `Q` / `Esc` | Quit |

## Signal Generation Formula

### BUY_SIDE_AVG (Top N Levels)

```
BUY_SIDE_AVG = Σ(quantity[i] * weight[i]) / Σ(weight[i])

where:
  i = 0 to N-1 (level index, 0 = best bid)
  weight[i] = decay_factor ^ i (default: 1.0 = equal weighting)
```

### SELL_SIDE_AVG (Top N Levels)

```
SELL_SIDE_AVG = Σ(quantity[i] * weight[i]) / Σ(weight[i])

where:
  i = 0 to N-1 (level index, 0 = best ask)
  weight[i] = decay_factor ^ i
```

### Imbalance Ratio

```
IMBALANCE_RATIO = BUY_SIDE_TOTAL / (BUY_SIDE_TOTAL + SELL_SIDE_TOTAL)

where:
  BUY_SIDE_TOTAL = Σ(quantity[i] * weight[i]) for top N bids
  SELL_SIDE_TOTAL = Σ(quantity[i] * weight[i]) for top N asks
```

### Signal Direction

```
if IMBALANCE_RATIO > threshold:
    direction = BUY
elif IMBALANCE_RATIO < (1 - threshold):
    direction = SELL
else:
    direction = NONE (no signal)
```

### Direction Agreement Filter (Optional)

When `--require-agreement` is enabled:

```
signal_valid = (direction_top5 == direction_top10) OR
               (direction_top5 == NONE) OR
               (direction_top10 == NONE)
```

## Exit Rules (Fixed - No Exceptions)

| Parameter | Value | Description |
|-----------|-------|-------------|
| Take Profit | +1 tick | Exit at entry ± 1 tick |
| Stop Loss | -1 tick | Exit at entry ∓ 1 tick |
| Max Hold Time | 5000 ms | Hard timeout, always enforced |

## Output Files

After backtest, the following files are generated in the output directory:

| File | Description |
|------|-------------|
| `*_summary.txt` | Human-readable results summary |
| `*_trades.csv` | Per-trade log with all details |
| `*_signals.csv` | Signal log with computed values |
| `*_equity.csv` | Equity curve data |

### Trade Log Format

```csv
entry_ts,symbol,side,qty,entry_px,exit_px,pnl,hold_ms,close_reason,imbalance,strength
```

### Signal Log Format

```csv
timestamp_ms,sequence,best_bid,best_ask,buy_avg5,sell_avg5,imbalance5,buy_avg10,sell_avg10,imbalance10,dir5,dir10,agree,final_dir,strength,valid,reason,pos_taken,pos_id
```

## Project Structure

```
HftScalpingStrategy/
├── Program.cs              # Main entry point
├── HftScalpingStrategy.cs  # Legacy single-file implementation
├── HftScalpingStrategy.csproj
├── README.md
├── Data/
│   ├── L2DataFormat.cs     # Data models and format specification
│   ├── L2DataLoader.cs     # CSV/JSONL loader and parser
│   ├── L2DataGenerator.cs  # Synthetic data generator
│   └── ReplayEngine.cs     # Event-driven replay engine
├── Core/
│   ├── SignalGenerator.cs  # Imbalance signal calculation
│   ├── PositionManager.cs  # Position tracking with TP/SL/timeout
│   └── BrokerInterface.cs  # Stub interface for broker integration
├── Backtest/
│   ├── BacktestEngine.cs   # Full backtest with logging
│   └── BacktestCli.cs      # CLI interface
├── UI/
│   └── ConsoleTui.cs       # Interactive TUI debugger
└── SampleData/             # Generated sample datasets
```

## Broker Integration

The `IBrokerApi` interface in `Core/BrokerInterface.cs` is a stub for future broker integration. To connect to a live broker:

1. Implement `IBrokerApi` for your broker's API
2. Handle order submission, cancellation, and modification
3. Subscribe to order update events
4. Connect market data feed to `ReplayEngine` or implement live feed

## Examples

### Basic Backtest

```bash
dotnet run -- backtest -d data.csv
```

### Backtest with Custom Parameters

```bash
dotnet run -- backtest -d data.csv \
  --threshold 0.65 \
  --require-agreement \
  --commission 0.0002 \
  -v
```

### Generate High-Imbalance Test Data

```bash
dotnet run -- generate -o ./TestData \
  --generate-count 100000 \
  --seed 12345
```

### Debug Specific Time Range

```bash
dotnet run -- backtest -d data.csv \
  --start 1702800000000 \
  --end 1702803600000 \
  -v
```

## License

Proprietary - All rights reserved.
