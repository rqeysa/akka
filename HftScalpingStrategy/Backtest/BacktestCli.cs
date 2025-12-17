// Backtest CLI - Command-line interface for running backtests
// Supports flexible parameter configuration and output options

using System;
using System.Collections.Generic;
using System.IO;
using HftScalpingStrategy.Core;
using HftScalpingStrategy.Data;

namespace HftScalpingStrategy.Backtest
{
    /// <summary>
    /// Command-line argument parser
    /// </summary>
    public class CliArgs
    {
        public string Command { get; set; } = "backtest";
        public string DataFile { get; set; }
        public string Symbol { get; set; } = "BTCUSD";
        public decimal TickSize { get; set; } = 0.01m;
        public decimal InitialCapital { get; set; } = 100000m;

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

        // Cost model
        public decimal CommissionRate { get; set; } = 0.0001m;
        public decimal SlippageTicks { get; set; } = 0m;

        // Date range (timestamps in ms)
        public long StartTime { get; set; } = 0;
        public long EndTime { get; set; } = 0;

        // Output
        public string OutputDir { get; set; } = "./backtest_output";
        public bool Verbose { get; set; } = false;
        public bool WriteSignalLog { get; set; } = true;
        public bool WriteTradeLog { get; set; } = true;
        public bool WriteEquityCurve { get; set; } = true;

        // Data generation
        public int GenerateCount { get; set; } = 10000;
        public int GenerateSeed { get; set; } = 42;

        public bool ShowHelp { get; set; } = false;

        public static CliArgs Parse(string[] args)
        {
            var result = new CliArgs();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();

                switch (arg)
                {
                    case "backtest":
                    case "generate":
                    case "help":
                        result.Command = arg;
                        break;

                    case "-d":
                    case "--data":
                        if (i + 1 < args.Length) result.DataFile = args[++i];
                        break;

                    case "-s":
                    case "--symbol":
                        if (i + 1 < args.Length) result.Symbol = args[++i];
                        break;

                    case "-t":
                    case "--tick":
                        if (i + 1 < args.Length) result.TickSize = decimal.Parse(args[++i]);
                        break;

                    case "-c":
                    case "--capital":
                        if (i + 1 < args.Length) result.InitialCapital = decimal.Parse(args[++i]);
                        break;

                    case "--top-levels":
                        if (i + 1 < args.Length) result.TopLevels = int.Parse(args[++i]);
                        break;

                    case "--extended-levels":
                        if (i + 1 < args.Length) result.ExtendedLevels = int.Parse(args[++i]);
                        break;

                    case "--threshold":
                        if (i + 1 < args.Length) result.ImbalanceThreshold = decimal.Parse(args[++i]);
                        break;

                    case "--require-agreement":
                        result.RequireAgreement = true;
                        break;

                    case "--no-extended":
                        result.UseExtendedLevels = false;
                        break;

                    case "--position-size":
                        if (i + 1 < args.Length) result.PositionSize = decimal.Parse(args[++i]);
                        break;

                    case "--use-percent":
                        result.UsePercentageSizing = true;
                        break;

                    case "--capital-pct":
                        if (i + 1 < args.Length) result.CapitalPercentage = decimal.Parse(args[++i]);
                        break;

                    case "--commission":
                        if (i + 1 < args.Length) result.CommissionRate = decimal.Parse(args[++i]);
                        break;

                    case "--slippage":
                        if (i + 1 < args.Length) result.SlippageTicks = decimal.Parse(args[++i]);
                        break;

                    case "--start":
                        if (i + 1 < args.Length) result.StartTime = long.Parse(args[++i]);
                        break;

                    case "--end":
                        if (i + 1 < args.Length) result.EndTime = long.Parse(args[++i]);
                        break;

                    case "-o":
                    case "--output":
                        if (i + 1 < args.Length) result.OutputDir = args[++i];
                        break;

                    case "-v":
                    case "--verbose":
                        result.Verbose = true;
                        break;

                    case "--no-signal-log":
                        result.WriteSignalLog = false;
                        break;

                    case "--no-trade-log":
                        result.WriteTradeLog = false;
                        break;

                    case "--no-equity":
                        result.WriteEquityCurve = false;
                        break;

                    case "--generate-count":
                        if (i + 1 < args.Length) result.GenerateCount = int.Parse(args[++i]);
                        break;

                    case "--seed":
                        if (i + 1 < args.Length) result.GenerateSeed = int.Parse(args[++i]);
                        break;

                    case "-h":
                    case "--help":
                        result.ShowHelp = true;
                        break;
                }
            }

            return result;
        }

        public static void PrintHelp()
        {
            Console.WriteLine(@"
HFT Scalping Strategy - Backtest CLI
=====================================

USAGE:
  dotnet run -- backtest -d <data_file> [options]
  dotnet run -- generate -o <output_dir> [options]
  dotnet run -- help

COMMANDS:
  backtest     Run backtest on historical L2 data
  generate     Generate synthetic L2 data for testing
  help         Show this help message

BACKTEST OPTIONS:
  -d, --data <file>         Input L2 data file (CSV or JSONL) [required]
  -s, --symbol <sym>        Trading symbol (default: BTCUSD)
  -t, --tick <size>         Tick size (default: 0.01)
  -c, --capital <amount>    Initial capital (default: 100000)

  Signal Parameters:
  --top-levels <n>          Levels for primary imbalance (default: 5)
  --extended-levels <n>     Levels for extended imbalance (default: 10)
  --threshold <ratio>       Imbalance threshold 0.5-1.0 (default: 0.6)
  --require-agreement       Require top5/top10 direction agreement
  --no-extended             Disable extended (10-level) analysis

  Position Parameters:
  --position-size <qty>     Fixed position size (default: 1.0)
  --use-percent             Use percentage-based sizing
  --capital-pct <pct>       Capital % per trade (default: 0.02)

  Cost Model:
  --commission <rate>       Commission rate (default: 0.0001 = 1bp)
  --slippage <ticks>        Slippage in ticks (default: 0)

  Date Range:
  --start <timestamp_ms>    Start timestamp filter
  --end <timestamp_ms>      End timestamp filter

  Output:
  -o, --output <dir>        Output directory (default: ./backtest_output)
  -v, --verbose             Verbose logging
  --no-signal-log           Don't write signal log
  --no-trade-log            Don't write trade log
  --no-equity               Don't write equity curve

GENERATE OPTIONS:
  -o, --output <dir>        Output directory for generated data
  --generate-count <n>      Number of events to generate (default: 10000)
  --seed <n>                Random seed for reproducibility (default: 42)
  -s, --symbol <sym>        Symbol for generated data
  -t, --tick <size>         Tick size for generated data

EXAMPLES:
  # Run backtest on data file
  dotnet run -- backtest -d data/btc_l2.csv -s BTCUSD -t 0.01

  # Run with custom parameters
  dotnet run -- backtest -d data.csv --threshold 0.65 --require-agreement

  # Generate test data
  dotnet run -- generate -o ./SampleData --generate-count 50000

  # Backtest with percentage sizing
  dotnet run -- backtest -d data.csv --use-percent --capital-pct 0.03
");
        }
    }

    /// <summary>
    /// CLI entry point
    /// </summary>
    public static class BacktestCli
    {
        public static int Run(string[] args)
        {
            var cliArgs = CliArgs.Parse(args);

            if (cliArgs.ShowHelp || cliArgs.Command == "help")
            {
                CliArgs.PrintHelp();
                return 0;
            }

            switch (cliArgs.Command)
            {
                case "backtest":
                    return RunBacktest(cliArgs);

                case "generate":
                    return RunGenerate(cliArgs);

                default:
                    Console.WriteLine($"Unknown command: {cliArgs.Command}");
                    CliArgs.PrintHelp();
                    return 1;
            }
        }

        private static int RunBacktest(CliArgs args)
        {
            if (string.IsNullOrEmpty(args.DataFile))
            {
                Console.WriteLine("Error: Data file is required. Use -d or --data option.");
                return 1;
            }

            if (!File.Exists(args.DataFile))
            {
                Console.WriteLine($"Error: Data file not found: {args.DataFile}");
                return 1;
            }

            Console.WriteLine("HFT Scalping Strategy - Backtest");
            Console.WriteLine("=================================");
            Console.WriteLine();

            // Build configurations
            var backtestConfig = new BacktestConfig
            {
                Symbol = args.Symbol,
                TickSize = args.TickSize,
                InitialCapital = args.InitialCapital,
                CommissionRate = args.CommissionRate,
                SlippageTicks = args.SlippageTicks,
                OutputDirectory = args.OutputDir,
                Verbose = args.Verbose,
                WriteSignalLog = args.WriteSignalLog,
                WriteTradeLog = args.WriteTradeLog,
                WriteEquityCurve = args.WriteEquityCurve
            };

            var signalConfig = new SignalConfig
            {
                TopLevels = args.TopLevels,
                ExtendedLevels = args.ExtendedLevels,
                ImbalanceThreshold = args.ImbalanceThreshold,
                RequireDirectionAgreement = args.RequireAgreement,
                UseExtendedLevels = args.UseExtendedLevels
            };

            var positionConfig = new PositionConfig
            {
                FixedPositionSize = args.PositionSize,
                UsePercentageSizing = args.UsePercentageSizing,
                CapitalPercentage = args.CapitalPercentage
            };

            // Print configuration
            Console.WriteLine("Configuration:");
            Console.WriteLine($"  Data file: {args.DataFile}");
            Console.WriteLine($"  Symbol: {args.Symbol}");
            Console.WriteLine($"  Tick size: {args.TickSize}");
            Console.WriteLine($"  Initial capital: {args.InitialCapital:N0}");
            Console.WriteLine($"  Top levels: {args.TopLevels}");
            Console.WriteLine($"  Extended levels: {args.ExtendedLevels}");
            Console.WriteLine($"  Imbalance threshold: {args.ImbalanceThreshold:P0}");
            Console.WriteLine($"  Require agreement: {args.RequireAgreement}");
            Console.WriteLine($"  Position size: {args.PositionSize}");
            Console.WriteLine($"  Commission rate: {args.CommissionRate:P2}");
            Console.WriteLine();

            // Create load options
            var loadOptions = new L2LoadOptions
            {
                Symbol = args.Symbol,
                StartTimestampMs = args.StartTime,
                EndTimestampMs = args.EndTime
            };

            // Run backtest
            var engine = new BacktestEngine(backtestConfig, signalConfig, positionConfig);
            engine.OnLog += (s, msg) => Console.WriteLine(msg);

            try
            {
                var result = engine.Run(args.DataFile, loadOptions);
                Console.WriteLine();
                Console.WriteLine(result.GetSummary());
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error running backtest: {ex.Message}");
                if (args.Verbose)
                    Console.WriteLine(ex.StackTrace);
                return 1;
            }
        }

        private static int RunGenerate(CliArgs args)
        {
            string outputDir = args.OutputDir;
            if (string.IsNullOrEmpty(outputDir))
                outputDir = "./SampleData";

            Console.WriteLine("HFT Scalping Strategy - Data Generator");
            Console.WriteLine("======================================");
            Console.WriteLine();
            Console.WriteLine($"Output directory: {outputDir}");
            Console.WriteLine($"Event count: {args.GenerateCount:N0}");
            Console.WriteLine($"Seed: {args.GenerateSeed}");
            Console.WriteLine();

            try
            {
                Directory.CreateDirectory(outputDir);

                var config = new L2GeneratorConfig
                {
                    Symbol = args.Symbol,
                    TickSize = args.TickSize,
                    StartPrice = 50000m,
                    LevelsPerSide = 10,
                    AverageIntervalMs = 100,
                    ImbalanceRegimeProbability = 0.2,
                    SnapshotFrequency = 100,
                    Seed = args.GenerateSeed
                };

                var generator = new L2DataGenerator(config);

                string filename = $"{args.Symbol.ToLower()}_{args.GenerateCount / 1000}k_seed{args.GenerateSeed}.csv";
                string filepath = Path.Combine(outputDir, filename);

                Console.WriteLine($"Generating {args.GenerateCount:N0} events...");
                generator.GenerateToCsv(args.GenerateCount, filepath);
                Console.WriteLine($"Generated: {filepath}");

                // Also generate sample datasets if output is SampleData
                if (outputDir.Contains("SampleData"))
                {
                    Console.WriteLine();
                    Console.WriteLine("Generating additional sample datasets...");
                    L2DataGenerator.GenerateSampleDatasets(outputDir);
                }

                Console.WriteLine();
                Console.WriteLine("Done!");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error generating data: {ex.Message}");
                if (args.Verbose)
                    Console.WriteLine(ex.StackTrace);
                return 1;
            }
        }
    }
}
