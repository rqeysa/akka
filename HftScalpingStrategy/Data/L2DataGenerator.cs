// Synthetic L2 Data Generator
// Generates realistic order book data for testing and development

using System;
using System.Collections.Generic;
using System.IO;

namespace HftScalpingStrategy.Data
{
    /// <summary>
    /// Configuration for synthetic data generation
    /// </summary>
    public class L2GeneratorConfig
    {
        /// <summary>Trading symbol</summary>
        public string Symbol { get; set; } = "BTCUSD";

        /// <summary>Starting price</summary>
        public decimal StartPrice { get; set; } = 50000m;

        /// <summary>Tick size (minimum price increment)</summary>
        public decimal TickSize { get; set; } = 0.01m;

        /// <summary>Number of price levels per side</summary>
        public int LevelsPerSide { get; set; } = 10;

        /// <summary>Base quantity at each level</summary>
        public decimal BaseQuantity { get; set; } = 10m;

        /// <summary>Quantity variation factor (0-1)</summary>
        public double QuantityVariation { get; set; } = 0.5;

        /// <summary>Average interval between events in ms</summary>
        public int AverageIntervalMs { get; set; } = 100;

        /// <summary>Interval variation factor (0-1)</summary>
        public double IntervalVariation { get; set; } = 0.3;

        /// <summary>Probability of price trending (0-1)</summary>
        public double TrendProbability { get; set; } = 0.52;

        /// <summary>Price volatility (standard deviation in ticks)</summary>
        public double PriceVolatility { get; set; } = 2.0;

        /// <summary>Probability of imbalance regime (0-1)</summary>
        public double ImbalanceRegimeProbability { get; set; } = 0.2;

        /// <summary>Imbalance strength when in regime (ratio)</summary>
        public double ImbalanceStrength { get; set; } = 2.5;

        /// <summary>Average duration of imbalance regime in events</summary>
        public int ImbalanceRegimeDuration { get; set; } = 20;

        /// <summary>Snapshot frequency (every N events)</summary>
        public int SnapshotFrequency { get; set; } = 100;

        /// <summary>Gap injection probability (for testing gap handling)</summary>
        public double GapInjectionProbability { get; set; } = 0.0;

        /// <summary>Average gap size when injected</summary>
        public int AverageGapSize { get; set; } = 5;

        /// <summary>Random seed (0 = random)</summary>
        public int Seed { get; set; } = 42;
    }

    /// <summary>
    /// Imbalance regime for testing
    /// </summary>
    public enum ImbalanceRegime
    {
        Neutral,
        BuyPressure,
        SellPressure
    }

    /// <summary>
    /// Generates synthetic L2 order book data
    /// </summary>
    public class L2DataGenerator
    {
        private readonly L2GeneratorConfig _config;
        private readonly Random _random;

        private decimal _currentPrice;
        private long _currentTimestamp;
        private long _currentSequence;
        private ImbalanceRegime _currentRegime;
        private int _regimeEventsRemaining;
        private decimal _trendDirection;

        public L2DataGenerator(L2GeneratorConfig config = null)
        {
            _config = config ?? new L2GeneratorConfig();
            _random = _config.Seed == 0 ? new Random() : new Random(_config.Seed);
        }

        /// <summary>
        /// Generate a list of L2 records
        /// </summary>
        public List<L2Record> Generate(int eventCount, long startTimestampMs = 0)
        {
            if (startTimestampMs == 0)
                startTimestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            Initialize(startTimestampMs);

            var records = new List<L2Record>();

            // Generate initial snapshot
            records.AddRange(GenerateSnapshot());

            for (int i = 1; i < eventCount; i++)
            {
                // Check if we should inject a gap
                if (_config.GapInjectionProbability > 0 && _random.NextDouble() < _config.GapInjectionProbability)
                {
                    int gapSize = (int)(_config.AverageGapSize * (0.5 + _random.NextDouble()));
                    _currentSequence += gapSize;
                }

                // Update regime
                UpdateRegime();

                // Update price
                UpdatePrice();

                // Advance time
                AdvanceTime();

                // Check for snapshot
                if (i % _config.SnapshotFrequency == 0)
                {
                    records.AddRange(GenerateSnapshot());
                }
                else
                {
                    // Generate delta updates (1-3 levels changed)
                    int updateCount = 1 + _random.Next(3);
                    for (int j = 0; j < updateCount; j++)
                    {
                        records.Add(GenerateDelta());
                    }
                }
            }

            return records;
        }

        /// <summary>
        /// Generate and save to CSV file
        /// </summary>
        public void GenerateToCsv(int eventCount, string filePath, long startTimestampMs = 0)
        {
            var records = Generate(eventCount, startTimestampMs);
            L2DataLoader.SaveToCsv(records, filePath);
        }

        /// <summary>
        /// Generate and save to JSONL file
        /// </summary>
        public void GenerateToJsonL(int eventCount, string filePath, long startTimestampMs = 0)
        {
            var records = Generate(eventCount, startTimestampMs);
            L2DataLoader.SaveToJsonL(records, filePath);
        }

        /// <summary>
        /// Stream generated records (memory efficient)
        /// </summary>
        public IEnumerable<L2Record> Stream(int eventCount, long startTimestampMs = 0)
        {
            if (startTimestampMs == 0)
                startTimestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            Initialize(startTimestampMs);

            // Initial snapshot
            foreach (var record in GenerateSnapshot())
                yield return record;

            for (int i = 1; i < eventCount; i++)
            {
                if (_config.GapInjectionProbability > 0 && _random.NextDouble() < _config.GapInjectionProbability)
                {
                    int gapSize = (int)(_config.AverageGapSize * (0.5 + _random.NextDouble()));
                    _currentSequence += gapSize;
                }

                UpdateRegime();
                UpdatePrice();
                AdvanceTime();

                if (i % _config.SnapshotFrequency == 0)
                {
                    foreach (var record in GenerateSnapshot())
                        yield return record;
                }
                else
                {
                    int updateCount = 1 + _random.Next(3);
                    for (int j = 0; j < updateCount; j++)
                        yield return GenerateDelta();
                }
            }
        }

        private void Initialize(long startTimestampMs)
        {
            _currentPrice = _config.StartPrice;
            _currentTimestamp = startTimestampMs;
            _currentSequence = 1;
            _currentRegime = ImbalanceRegime.Neutral;
            _regimeEventsRemaining = 0;
            _trendDirection = 0;
        }

        private void UpdateRegime()
        {
            if (_regimeEventsRemaining > 0)
            {
                _regimeEventsRemaining--;
                if (_regimeEventsRemaining == 0)
                {
                    _currentRegime = ImbalanceRegime.Neutral;
                }
                return;
            }

            // Chance to enter imbalance regime
            if (_random.NextDouble() < _config.ImbalanceRegimeProbability)
            {
                _currentRegime = _random.NextDouble() > 0.5 ? ImbalanceRegime.BuyPressure : ImbalanceRegime.SellPressure;
                _regimeEventsRemaining = (int)(_config.ImbalanceRegimeDuration * (0.5 + _random.NextDouble()));
            }
        }

        private void UpdatePrice()
        {
            // Random walk with trend
            double direction = _random.NextDouble() < _config.TrendProbability ? 1 : -1;

            // Regime influences direction
            if (_currentRegime == ImbalanceRegime.BuyPressure)
                direction = _random.NextDouble() < 0.7 ? 1 : -1;
            else if (_currentRegime == ImbalanceRegime.SellPressure)
                direction = _random.NextDouble() < 0.7 ? -1 : 1;

            // Apply volatility
            double magnitude = _random.NextDouble() * _config.PriceVolatility;
            _currentPrice += (decimal)(direction * magnitude) * _config.TickSize;

            // Ensure price stays positive
            if (_currentPrice < _config.TickSize * 100)
                _currentPrice = _config.TickSize * 100;
        }

        private void AdvanceTime()
        {
            double variation = 1.0 + (_random.NextDouble() - 0.5) * 2 * _config.IntervalVariation;
            int interval = (int)(_config.AverageIntervalMs * variation);
            _currentTimestamp += Math.Max(1, interval);
        }

        private List<L2Record> GenerateSnapshot()
        {
            var records = new List<L2Record>();
            long snapshotSeq = _currentSequence++;

            decimal bidPrice = _currentPrice - _config.TickSize;
            decimal askPrice = _currentPrice + _config.TickSize;

            // Generate bid levels
            for (int i = 0; i < _config.LevelsPerSide; i++)
            {
                decimal quantity = GenerateQuantity(BookSide.Bid, i);
                int orderCount = 1 + _random.Next(10);

                records.Add(new L2Record(
                    _currentTimestamp, snapshotSeq, L2RecordType.Snapshot,
                    _config.Symbol, BookSide.Bid, bidPrice, quantity, orderCount));

                bidPrice -= _config.TickSize;
            }

            // Generate ask levels
            for (int i = 0; i < _config.LevelsPerSide; i++)
            {
                decimal quantity = GenerateQuantity(BookSide.Ask, i);
                int orderCount = 1 + _random.Next(10);

                records.Add(new L2Record(
                    _currentTimestamp, snapshotSeq, L2RecordType.Snapshot,
                    _config.Symbol, BookSide.Ask, askPrice, quantity, orderCount));

                askPrice += _config.TickSize;
            }

            return records;
        }

        private L2Record GenerateDelta()
        {
            BookSide side = _random.NextDouble() > 0.5 ? BookSide.Bid : BookSide.Ask;
            int levelIndex = _random.Next(_config.LevelsPerSide);

            decimal price;
            if (side == BookSide.Bid)
                price = _currentPrice - _config.TickSize * (1 + levelIndex);
            else
                price = _currentPrice + _config.TickSize * (1 + levelIndex);

            // Small chance of level removal
            decimal quantity = _random.NextDouble() < 0.1 ? 0 : GenerateQuantity(side, levelIndex);
            int orderCount = quantity > 0 ? 1 + _random.Next(10) : 0;

            return new L2Record(
                _currentTimestamp, _currentSequence++, L2RecordType.Delta,
                _config.Symbol, side, price, quantity, orderCount);
        }

        private decimal GenerateQuantity(BookSide side, int levelIndex)
        {
            double baseQty = (double)_config.BaseQuantity;

            // Apply level decay (deeper levels have less liquidity on average)
            baseQty *= Math.Pow(0.9, levelIndex);

            // Apply variation
            double variation = 1.0 + (_random.NextDouble() - 0.5) * 2 * _config.QuantityVariation;
            baseQty *= variation;

            // Apply regime imbalance
            if (_currentRegime == ImbalanceRegime.BuyPressure)
            {
                if (side == BookSide.Bid)
                    baseQty *= _config.ImbalanceStrength;
                else
                    baseQty /= _config.ImbalanceStrength;
            }
            else if (_currentRegime == ImbalanceRegime.SellPressure)
            {
                if (side == BookSide.Ask)
                    baseQty *= _config.ImbalanceStrength;
                else
                    baseQty /= _config.ImbalanceStrength;
            }

            return Math.Max(0.01m, (decimal)Math.Round(baseQty, 2));
        }

        /// <summary>
        /// Generate sample datasets for different scenarios
        /// </summary>
        public static void GenerateSampleDatasets(string outputDir)
        {
            Directory.CreateDirectory(outputDir);

            // 1. Basic test dataset (small, quick iteration)
            var basicConfig = new L2GeneratorConfig
            {
                Symbol = "BTCUSD",
                StartPrice = 50000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 100,
                ImbalanceRegimeProbability = 0.15,
                SnapshotFrequency = 50,
                Seed = 42
            };
            var basicGen = new L2DataGenerator(basicConfig);
            basicGen.GenerateToCsv(1000, Path.Combine(outputDir, "basic_1k.csv"));
            Console.WriteLine("Generated: basic_1k.csv (1,000 events)");

            // 2. Medium dataset (typical backtest)
            var mediumConfig = new L2GeneratorConfig
            {
                Symbol = "BTCUSD",
                StartPrice = 50000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 100,
                ImbalanceRegimeProbability = 0.2,
                ImbalanceStrength = 2.0,
                SnapshotFrequency = 100,
                Seed = 123
            };
            var mediumGen = new L2DataGenerator(mediumConfig);
            mediumGen.GenerateToCsv(10000, Path.Combine(outputDir, "medium_10k.csv"));
            Console.WriteLine("Generated: medium_10k.csv (10,000 events)");

            // 3. High imbalance dataset (for signal testing)
            var imbalanceConfig = new L2GeneratorConfig
            {
                Symbol = "BTCUSD",
                StartPrice = 50000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 50,
                ImbalanceRegimeProbability = 0.4,
                ImbalanceStrength = 3.0,
                ImbalanceRegimeDuration = 30,
                SnapshotFrequency = 100,
                Seed = 456
            };
            var imbalanceGen = new L2DataGenerator(imbalanceConfig);
            imbalanceGen.GenerateToCsv(5000, Path.Combine(outputDir, "high_imbalance_5k.csv"));
            Console.WriteLine("Generated: high_imbalance_5k.csv (5,000 events)");

            // 4. Dataset with gaps (for gap handling testing)
            var gapConfig = new L2GeneratorConfig
            {
                Symbol = "BTCUSD",
                StartPrice = 50000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 100,
                GapInjectionProbability = 0.02,
                AverageGapSize = 10,
                SnapshotFrequency = 100,
                Seed = 789
            };
            var gapGen = new L2DataGenerator(gapConfig);
            gapGen.GenerateToCsv(5000, Path.Combine(outputDir, "with_gaps_5k.csv"));
            Console.WriteLine("Generated: with_gaps_5k.csv (5,000 events with gaps)");

            // 5. JSONL format example
            var jsonConfig = new L2GeneratorConfig
            {
                Symbol = "ETHUSD",
                StartPrice = 3000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 100,
                Seed = 999
            };
            var jsonGen = new L2DataGenerator(jsonConfig);
            jsonGen.GenerateToJsonL(2000, Path.Combine(outputDir, "sample_2k.jsonl"));
            Console.WriteLine("Generated: sample_2k.jsonl (2,000 events, JSONL format)");

            // 6. Large dataset (stress test)
            var largeConfig = new L2GeneratorConfig
            {
                Symbol = "BTCUSD",
                StartPrice = 50000m,
                TickSize = 0.01m,
                LevelsPerSide = 10,
                AverageIntervalMs = 50,
                ImbalanceRegimeProbability = 0.25,
                SnapshotFrequency = 200,
                Seed = 12345
            };
            var largeGen = new L2DataGenerator(largeConfig);
            largeGen.GenerateToCsv(100000, Path.Combine(outputDir, "large_100k.csv"));
            Console.WriteLine("Generated: large_100k.csv (100,000 events)");
        }
    }
}
