// HFT Scalping Strategy - Main Entry Point
// Unified CLI for backtest, data generation, and TUI

using System;
using System.Threading.Tasks;
using HftScalpingStrategy.Backtest;
using HftScalpingStrategy.Data;
using HftScalpingStrategy.UI;

namespace HftScalpingStrategy
{
    public class Program
    {
        public static async Task<int> Main(string[] args)
        {
            Console.WriteLine("HFT Scalping Strategy v2.0");
            Console.WriteLine("==========================");
            Console.WriteLine();

            if (args.Length == 0)
            {
                PrintUsage();
                return 0;
            }

            string command = args[0].ToLowerInvariant();

            switch (command)
            {
                case "backtest":
                case "bt":
                    return BacktestCli.Run(args);

                case "generate":
                case "gen":
                    return BacktestCli.Run(args);

                case "tui":
                case "ui":
                case "debug":
                    return await TuiCli.RunAsync(args);

                case "help":
                case "-h":
                case "--help":
                    PrintUsage();
                    return 0;

                case "version":
                case "-v":
                case "--version":
                    Console.WriteLine("HFT Scalping Strategy v2.0.0");
                    Console.WriteLine("Order Book Imbalance-Based Microstructure Trading");
                    return 0;

                default:
                    Console.WriteLine($"Unknown command: {command}");
                    Console.WriteLine();
                    PrintUsage();
                    return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine(@"USAGE:
  dotnet run -- <command> [options]

COMMANDS:
  backtest, bt    Run backtest on historical L2 data
  generate, gen   Generate synthetic L2 data for testing
  tui, ui, debug  Launch interactive TUI for debugging
  help            Show this help message
  version         Show version information

EXAMPLES:
  # Run backtest
  dotnet run -- backtest -d data/btcusd_l2.csv -s BTCUSD

  # Generate sample data
  dotnet run -- generate -o ./SampleData --generate-count 50000

  # Launch TUI debugger
  dotnet run -- tui -d data/btcusd_l2.csv

  # Show help for backtest command
  dotnet run -- backtest --help

For detailed options, run: dotnet run -- <command> --help
");
        }
    }
}
