// HFT Scalping Strategy - Main Entry Point
// Unified CLI for backtest, data generation, TUI, and web portal

using System;
using System.Threading.Tasks;
using HftScalpingStrategy.Backtest;
using HftScalpingStrategy.Data;
using HftScalpingStrategy.Portal;
using HftScalpingStrategy.UI;

namespace HftScalpingStrategy
{
    public class Program
    {
        public static async Task<int> Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 0;
            }

            string command = args[0].ToLowerInvariant();

            switch (command)
            {
                case "portal":
                case "web":
                case "dashboard":
                    return await PortalCli.RunAsync(args);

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
                    Console.WriteLine("HFT Scalping Strategy v2.1.0");
                    Console.WriteLine("Order Book Imbalance-Based Microstructure Trading");
                    Console.WriteLine("With Web Control Portal");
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
            Console.WriteLine(@"
╔══════════════════════════════════════════════════════════════╗
║         HFT Scalping Strategy - Control System               ║
╚══════════════════════════════════════════════════════════════╝

USAGE:
  dotnet run -- <command> [options]

COMMANDS:
  portal, web     🌐 Launch web control portal (RECOMMENDED)
  backtest, bt    📊 Run backtest on historical L2 data
  generate, gen   🔧 Generate synthetic L2 data for testing
  tui, debug      🖥️  Launch console TUI for debugging
  help            ❓ Show this help message
  version         ℹ️  Show version information

QUICK START:
  # Launch the web portal (opens browser)
  dotnet run -- portal

  # Pre-load data file
  dotnet run -- portal -d SampleData/medium_10k.csv

  # Run backtest
  dotnet run -- backtest -d SampleData/medium_10k.csv

  # Generate test data
  dotnet run -- generate -o ./SampleData --generate-count 50000

For detailed options, run: dotnet run -- <command> --help
");
        }
    }
}
