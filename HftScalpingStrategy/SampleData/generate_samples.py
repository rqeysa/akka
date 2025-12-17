#!/usr/bin/env python3
"""
Generate sample L2 order book data for HFT Scalping Strategy testing.
Run this script to create sample CSV files in the correct format.
"""

import random
import os

def generate_l2_data(
    filename: str,
    event_count: int,
    symbol: str = "BTCUSD",
    start_price: float = 50000.0,
    tick_size: float = 0.01,
    levels_per_side: int = 10,
    base_quantity: float = 10.0,
    avg_interval_ms: int = 100,
    imbalance_probability: float = 0.2,
    imbalance_strength: float = 2.5,
    imbalance_duration: int = 20,
    snapshot_frequency: int = 100,
    gap_probability: float = 0.0,
    seed: int = 42
):
    """Generate synthetic L2 order book data."""
    random.seed(seed)

    current_price = start_price
    current_ts = 1702800000000  # Fixed start time
    current_seq = 1

    # Regime tracking
    regime = 0  # 0=neutral, 1=buy pressure, -1=sell pressure
    regime_events_remaining = 0

    records = []

    def generate_snapshot():
        nonlocal current_seq
        seq = current_seq
        current_seq += 1

        snapshot_records = []
        bid_price = current_price - tick_size
        ask_price = current_price + tick_size

        # Generate bids
        for i in range(levels_per_side):
            qty = base_quantity * (0.5 + random.random()) * (0.9 ** i)
            if regime == 1:  # Buy pressure
                qty *= imbalance_strength
            elif regime == -1:  # Sell pressure
                qty /= imbalance_strength

            order_count = random.randint(1, 10)
            snapshot_records.append(
                f"{current_ts},{seq},0,{symbol},0,{bid_price:.8f},{qty:.8f},{order_count},{current_ts}"
            )
            bid_price -= tick_size

        # Generate asks
        for i in range(levels_per_side):
            qty = base_quantity * (0.5 + random.random()) * (0.9 ** i)
            if regime == -1:  # Sell pressure
                qty *= imbalance_strength
            elif regime == 1:  # Buy pressure
                qty /= imbalance_strength

            order_count = random.randint(1, 10)
            snapshot_records.append(
                f"{current_ts},{seq},0,{symbol},1,{ask_price:.8f},{qty:.8f},{order_count},{current_ts}"
            )
            ask_price += tick_size

        return snapshot_records

    def generate_delta():
        nonlocal current_seq
        seq = current_seq
        current_seq += 1

        side = random.randint(0, 1)
        level_idx = random.randint(0, levels_per_side - 1)

        if side == 0:  # Bid
            price = current_price - tick_size * (1 + level_idx)
        else:  # Ask
            price = current_price + tick_size * (1 + level_idx)

        # Small chance of level removal
        if random.random() < 0.1:
            qty = 0
            order_count = 0
        else:
            qty = base_quantity * (0.5 + random.random()) * (0.9 ** level_idx)
            if side == 0 and regime == 1:
                qty *= imbalance_strength
            elif side == 1 and regime == -1:
                qty *= imbalance_strength
            elif side == 0 and regime == -1:
                qty /= imbalance_strength
            elif side == 1 and regime == 1:
                qty /= imbalance_strength
            order_count = random.randint(1, 10)

        return f"{current_ts},{seq},1,{symbol},{side},{price:.8f},{qty:.8f},{order_count},{current_ts}"

    # Generate initial snapshot
    records.extend(generate_snapshot())

    for i in range(1, event_count):
        # Update regime
        if regime_events_remaining > 0:
            regime_events_remaining -= 1
            if regime_events_remaining == 0:
                regime = 0
        elif random.random() < imbalance_probability:
            regime = 1 if random.random() > 0.5 else -1
            regime_events_remaining = int(imbalance_duration * (0.5 + random.random()))

        # Update price (random walk)
        direction = 1 if random.random() < 0.52 else -1
        if regime == 1:
            direction = 1 if random.random() < 0.7 else -1
        elif regime == -1:
            direction = -1 if random.random() < 0.7 else 1

        magnitude = random.random() * 2
        current_price += direction * magnitude * tick_size
        current_price = max(tick_size * 100, current_price)

        # Advance time
        interval = int(avg_interval_ms * (0.5 + random.random()))
        current_ts += max(1, interval)

        # Inject gaps if configured
        if gap_probability > 0 and random.random() < gap_probability:
            current_seq += random.randint(1, 10)

        # Generate event
        if i % snapshot_frequency == 0:
            records.extend(generate_snapshot())
        else:
            # 1-3 delta updates
            for _ in range(random.randint(1, 3)):
                records.append(generate_delta())

    # Write to file
    with open(filename, 'w') as f:
        f.write("timestamp_ms,sequence,record_type,symbol,side,price,quantity,order_count,local_timestamp_ms\n")
        for record in records:
            f.write(record + "\n")

    print(f"Generated: {filename} ({len(records)} records)")


if __name__ == "__main__":
    output_dir = os.path.dirname(os.path.abspath(__file__))

    # 1. Basic test dataset (small, quick iteration)
    generate_l2_data(
        os.path.join(output_dir, "basic_1k.csv"),
        event_count=1000,
        imbalance_probability=0.15,
        snapshot_frequency=50,
        seed=42
    )

    # 2. Medium dataset (typical backtest)
    generate_l2_data(
        os.path.join(output_dir, "medium_10k.csv"),
        event_count=10000,
        imbalance_probability=0.2,
        imbalance_strength=2.0,
        snapshot_frequency=100,
        seed=123
    )

    # 3. High imbalance dataset (for signal testing)
    generate_l2_data(
        os.path.join(output_dir, "high_imbalance_5k.csv"),
        event_count=5000,
        avg_interval_ms=50,
        imbalance_probability=0.4,
        imbalance_strength=3.0,
        imbalance_duration=30,
        snapshot_frequency=100,
        seed=456
    )

    # 4. Dataset with gaps (for gap handling testing)
    generate_l2_data(
        os.path.join(output_dir, "with_gaps_5k.csv"),
        event_count=5000,
        gap_probability=0.02,
        snapshot_frequency=100,
        seed=789
    )

    # 5. Large dataset (stress test)
    generate_l2_data(
        os.path.join(output_dir, "large_100k.csv"),
        event_count=100000,
        avg_interval_ms=50,
        imbalance_probability=0.25,
        snapshot_frequency=200,
        seed=12345
    )

    print("\nAll sample datasets generated!")
    print("Run backtest with: dotnet run -- backtest -d SampleData/medium_10k.csv")
