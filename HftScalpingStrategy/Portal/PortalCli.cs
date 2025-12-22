// Portal CLI - Command-line interface for launching the portal
// Starts the web server and opens the browser

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace HftScalpingStrategy.Portal
{
    public static class PortalCli
    {
        public static async Task<int> RunAsync(string[] args)
        {
            int port = 8080;
            string dataFile = null;
            bool openBrowser = true;

            // Parse args
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                switch (arg)
                {
                    case "-p":
                    case "--port":
                        if (i + 1 < args.Length) int.TryParse(args[++i], out port);
                        break;
                    case "-d":
                    case "--data":
                        if (i + 1 < args.Length) dataFile = args[++i];
                        break;
                    case "--no-browser":
                        openBrowser = false;
                        break;
                    case "-h":
                    case "--help":
                        PrintHelp();
                        return 0;
                }
            }

            Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║         HFT Scalping Strategy - Control Portal               ║");
            Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
            Console.WriteLine();

            // Create controller
            var controller = new BotController();

            // Load data if provided
            if (!string.IsNullOrEmpty(dataFile))
            {
                if (File.Exists(dataFile))
                {
                    controller.LoadData(dataFile);
                }
                else
                {
                    Console.WriteLine($"Warning: Data file not found: {dataFile}");
                }
            }

            // Start server
            var server = new PortalServer(controller, port);

            try
            {
                server.Start();

                string url = $"http://localhost:{port}/";
                Console.WriteLine($"Portal running at: {url}");
                Console.WriteLine();
                Console.WriteLine("Press Ctrl+C to stop the server");
                Console.WriteLine();

                // Open browser
                if (openBrowser)
                {
                    OpenBrowser(url);
                }

                // Wait for Ctrl+C
                var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (s, e) =>
                {
                    e.Cancel = true;
                    cts.Cancel();
                };

                try
                {
                    await Task.Delay(Timeout.Infinite, cts.Token);
                }
                catch (TaskCanceledException)
                {
                    // Expected
                }
            }
            finally
            {
                server.Stop();
            }

            Console.WriteLine("Portal stopped.");
            return 0;
        }

        private static void OpenBrowser(string url)
        {
            try
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                {
                    Process.Start("xdg-open", url);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    Process.Start("open", url);
                }
            }
            catch
            {
                Console.WriteLine($"Could not open browser. Please navigate to: {url}");
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine(@"
HFT Scalping Strategy - Control Portal

USAGE:
  dotnet run -- portal [options]

OPTIONS:
  -p, --port <port>     Port number (default: 8080)
  -d, --data <file>     Pre-load data file
  --no-browser          Don't open browser automatically
  -h, --help            Show this help

EXAMPLES:
  dotnet run -- portal
  dotnet run -- portal -p 9000
  dotnet run -- portal -d SampleData/medium_10k.csv

The portal provides a web-based interface to:
  - Load and replay historical L2 data
  - View real-time order book and signals
  - Monitor positions and trades
  - Adjust strategy parameters
  - View performance metrics
");
        }
    }
}
