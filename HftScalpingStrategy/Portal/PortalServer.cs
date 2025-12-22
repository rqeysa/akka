// Portal Server - HTTP server for the bot control portal
// Serves static files and REST API for bot control

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HftScalpingStrategy.Portal
{
    /// <summary>
    /// Simple JSON serializer (no external deps)
    /// </summary>
    public static class SimpleJson
    {
        public static string Serialize(object obj)
        {
            if (obj == null) return "null";

            var type = obj.GetType();

            if (obj is string s)
                return $"\"{EscapeString(s)}\"";

            if (obj is bool b)
                return b ? "true" : "false";

            if (obj is int || obj is long || obj is double || obj is decimal || obj is float)
                return Convert.ToString(obj, System.Globalization.CultureInfo.InvariantCulture);

            if (type.IsEnum)
                return $"\"{obj}\"";

            if (obj is System.Collections.IEnumerable enumerable && !(obj is string))
            {
                var items = new List<string>();
                foreach (var item in enumerable)
                    items.Add(Serialize(item));
                return "[" + string.Join(",", items) + "]";
            }

            // Object
            var props = new List<string>();
            foreach (var prop in type.GetProperties())
            {
                if (!prop.CanRead) continue;
                try
                {
                    var value = prop.GetValue(obj);
                    var name = char.ToLower(prop.Name[0]) + prop.Name.Substring(1); // camelCase
                    props.Add($"\"{name}\":{Serialize(value)}");
                }
                catch { }
            }
            return "{" + string.Join(",", props) + "}";
        }

        private static string EscapeString(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\n", "\\n")
                    .Replace("\r", "\\r")
                    .Replace("\t", "\\t");
        }

        public static Dictionary<string, string> ParseJsonObject(string json)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(json)) return result;

            json = json.Trim();
            if (!json.StartsWith("{") || !json.EndsWith("}")) return result;

            json = json.Substring(1, json.Length - 2);

            int i = 0;
            while (i < json.Length)
            {
                // Skip whitespace
                while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
                if (i >= json.Length) break;

                // Find key
                if (json[i] != '"') { i++; continue; }
                i++;
                int keyStart = i;
                while (i < json.Length && json[i] != '"') i++;
                string key = json.Substring(keyStart, i - keyStart);
                i++;

                // Find colon
                while (i < json.Length && json[i] != ':') i++;
                i++;

                // Skip whitespace
                while (i < json.Length && char.IsWhiteSpace(json[i])) i++;

                // Get value
                string value = "";
                if (json[i] == '"')
                {
                    i++;
                    int valStart = i;
                    while (i < json.Length && json[i] != '"') i++;
                    value = json.Substring(valStart, i - valStart);
                    i++;
                }
                else if (json[i] == '{' || json[i] == '[')
                {
                    // Skip nested objects/arrays
                    int depth = 1;
                    int valStart = i;
                    i++;
                    while (i < json.Length && depth > 0)
                    {
                        if (json[i] == '{' || json[i] == '[') depth++;
                        else if (json[i] == '}' || json[i] == ']') depth--;
                        i++;
                    }
                    value = json.Substring(valStart, i - valStart);
                }
                else
                {
                    int valStart = i;
                    while (i < json.Length && json[i] != ',' && json[i] != '}') i++;
                    value = json.Substring(valStart, i - valStart).Trim();
                }

                result[key] = value;

                // Find comma or end
                while (i < json.Length && json[i] != ',' && json[i] != '}') i++;
                if (i < json.Length && json[i] == ',') i++;
            }

            return result;
        }
    }

    /// <summary>
    /// HTTP server for the portal
    /// </summary>
    public class PortalServer
    {
        private readonly BotController _controller;
        private readonly HttpListener _listener;
        private readonly string _wwwRoot;
        private readonly int _port;
        private CancellationTokenSource _cts;
        private Task _serverTask;
        private readonly List<HttpListenerResponse> _sseClients = new List<HttpListenerResponse>();
        private readonly object _sseLock = new object();

        public PortalServer(BotController controller, int port = 8080, string wwwRoot = null)
        {
            _controller = controller;
            _port = port;
            _wwwRoot = wwwRoot ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Portal", "wwwroot");

            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://+:{port}/");

            _controller.OnStateChanged += BroadcastState;
            _controller.OnLog += BroadcastLog;
        }

        public void Start()
        {
            try
            {
                _listener.Start();
            }
            catch (HttpListenerException)
            {
                // Try localhost only if can't bind to all interfaces
                _listener.Prefixes.Clear();
                _listener.Prefixes.Add($"http://localhost:{_port}/");
                _listener.Start();
            }

            _cts = new CancellationTokenSource();
            _serverTask = Task.Run(() => ServerLoop(_cts.Token));

            Console.WriteLine($"Portal server started at http://localhost:{_port}/");
        }

        public void Stop()
        {
            _cts?.Cancel();
            _listener?.Stop();
            Console.WriteLine("Portal server stopped");
        }

        private async Task ServerLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(context));
                }
                catch (HttpListenerException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Server error: {ex.Message}");
                }
            }
        }

        private async Task HandleRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            try
            {
                string path = request.Url.AbsolutePath;

                // CORS headers
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (request.HttpMethod == "OPTIONS")
                {
                    response.StatusCode = 200;
                    response.Close();
                    return;
                }

                // API routes
                if (path.StartsWith("/api/"))
                {
                    await HandleApiRequest(path, request, response);
                    return;
                }

                // SSE endpoint
                if (path == "/events")
                {
                    await HandleSseConnection(response);
                    return;
                }

                // Static files
                await ServeStaticFile(path, response);
            }
            catch (Exception ex)
            {
                try
                {
                    response.StatusCode = 500;
                    byte[] error = Encoding.UTF8.GetBytes($"{{\"error\":\"{ex.Message}\"}}");
                    response.ContentType = "application/json";
                    await response.OutputStream.WriteAsync(error, 0, error.Length);
                }
                catch { }
            }
            finally
            {
                try { response.Close(); } catch { }
            }
        }

        private async Task HandleApiRequest(string path, HttpListenerRequest request, HttpListenerResponse response)
        {
            response.ContentType = "application/json";
            string result = "{}";

            switch (path)
            {
                case "/api/state":
                    result = SimpleJson.Serialize(_controller.GetState());
                    break;

                case "/api/config":
                    if (request.HttpMethod == "GET")
                    {
                        result = SimpleJson.Serialize(_controller.Config);
                    }
                    else if (request.HttpMethod == "POST")
                    {
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            string body = await reader.ReadToEndAsync();
                            var config = ParseConfig(body);
                            _controller.UpdateConfig(config);
                            result = SimpleJson.Serialize(_controller.Config);
                        }
                    }
                    break;

                case "/api/load":
                    if (request.HttpMethod == "POST")
                    {
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            string body = await reader.ReadToEndAsync();
                            var data = SimpleJson.ParseJsonObject(body);
                            if (data.TryGetValue("path", out string filePath))
                            {
                                _controller.LoadData(filePath);
                                result = "{\"success\":true}";
                            }
                            else
                            {
                                result = "{\"error\":\"Missing path\"}";
                            }
                        }
                    }
                    break;

                case "/api/start":
                    _controller.Start();
                    result = "{\"success\":true}";
                    break;

                case "/api/pause":
                    _controller.Pause();
                    result = "{\"success\":true}";
                    break;

                case "/api/resume":
                    _controller.Resume();
                    result = "{\"success\":true}";
                    break;

                case "/api/stop":
                    _controller.Stop();
                    result = "{\"success\":true}";
                    break;

                case "/api/reset":
                    _controller.Reset();
                    result = "{\"success\":true}";
                    break;

                case "/api/step":
                    int count = 1;
                    if (request.HttpMethod == "POST")
                    {
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            string body = await reader.ReadToEndAsync();
                            var data = SimpleJson.ParseJsonObject(body);
                            if (data.TryGetValue("count", out string countStr))
                                int.TryParse(countStr, out count);
                        }
                    }
                    _controller.Step(count);
                    result = "{\"success\":true}";
                    break;

                case "/api/seek":
                    if (request.HttpMethod == "POST")
                    {
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            string body = await reader.ReadToEndAsync();
                            var data = SimpleJson.ParseJsonObject(body);
                            if (data.TryGetValue("percent", out string pctStr))
                            {
                                if (double.TryParse(pctStr, out double pct))
                                    _controller.SeekToPercent(pct);
                            }
                            else if (data.TryGetValue("index", out string idxStr))
                            {
                                if (int.TryParse(idxStr, out int idx))
                                    _controller.SeekToIndex(idx);
                            }
                        }
                    }
                    result = "{\"success\":true}";
                    break;

                case "/api/files":
                    // List available data files
                    var files = new List<string>();
                    string sampleDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SampleData");
                    if (Directory.Exists(sampleDir))
                    {
                        foreach (var file in Directory.GetFiles(sampleDir, "*.csv"))
                            files.Add(Path.GetFileName(file));
                        foreach (var file in Directory.GetFiles(sampleDir, "*.jsonl"))
                            files.Add(Path.GetFileName(file));
                    }
                    result = SimpleJson.Serialize(new { files = files, directory = sampleDir });
                    break;

                default:
                    response.StatusCode = 404;
                    result = "{\"error\":\"Not found\"}";
                    break;
            }

            byte[] buffer = Encoding.UTF8.GetBytes(result);
            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
        }

        private BotConfig ParseConfig(string json)
        {
            var config = new BotConfig();
            var data = SimpleJson.ParseJsonObject(json);

            if (data.TryGetValue("symbol", out string symbol)) config.Symbol = symbol;
            if (data.TryGetValue("tickSize", out string tickSize)) decimal.TryParse(tickSize, out config.TickSize);
            if (data.TryGetValue("topLevels", out string topLevels)) int.TryParse(topLevels, out config.TopLevels);
            if (data.TryGetValue("extendedLevels", out string extLevels)) int.TryParse(extLevels, out config.ExtendedLevels);
            if (data.TryGetValue("imbalanceThreshold", out string threshold)) decimal.TryParse(threshold, out config.ImbalanceThreshold);
            if (data.TryGetValue("requireAgreement", out string reqAgree)) config.RequireAgreement = reqAgree == "true";
            if (data.TryGetValue("useExtendedLevels", out string useExt)) config.UseExtendedLevels = useExt == "true";
            if (data.TryGetValue("positionSize", out string posSize)) decimal.TryParse(posSize, out config.PositionSize);
            if (data.TryGetValue("usePercentageSizing", out string usePct)) config.UsePercentageSizing = usePct == "true";
            if (data.TryGetValue("capitalPercentage", out string capPct)) decimal.TryParse(capPct, out config.CapitalPercentage);
            if (data.TryGetValue("initialCapital", out string initCap)) decimal.TryParse(initCap, out config.InitialCapital);
            if (data.TryGetValue("replaySpeedMs", out string speed)) int.TryParse(speed, out config.ReplaySpeedMs);
            if (data.TryGetValue("stepSize", out string stepSz)) int.TryParse(stepSz, out config.StepSize);

            return config;
        }

        private async Task HandleSseConnection(HttpListenerResponse response)
        {
            response.ContentType = "text/event-stream";
            response.Headers.Add("Cache-Control", "no-cache");
            response.Headers.Add("Connection", "keep-alive");

            lock (_sseLock)
            {
                _sseClients.Add(response);
            }

            // Send initial state
            try
            {
                var state = _controller.GetState();
                string data = $"event: state\ndata: {SimpleJson.Serialize(state)}\n\n";
                byte[] buffer = Encoding.UTF8.GetBytes(data);
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                await response.OutputStream.FlushAsync();

                // Keep connection alive
                while (true)
                {
                    await Task.Delay(30000); // Send ping every 30s
                    byte[] ping = Encoding.UTF8.GetBytes(": ping\n\n");
                    await response.OutputStream.WriteAsync(ping, 0, ping.Length);
                    await response.OutputStream.FlushAsync();
                }
            }
            catch
            {
                lock (_sseLock)
                {
                    _sseClients.Remove(response);
                }
            }
        }

        private void BroadcastState(object sender, StateChangedEventArgs e)
        {
            BroadcastSse("state", SimpleJson.Serialize(e.State));
        }

        private void BroadcastLog(object sender, LogEntry e)
        {
            BroadcastSse("log", SimpleJson.Serialize(e));
        }

        private void BroadcastSse(string eventType, string data)
        {
            string message = $"event: {eventType}\ndata: {data}\n\n";
            byte[] buffer = Encoding.UTF8.GetBytes(message);

            List<HttpListenerResponse> toRemove = new List<HttpListenerResponse>();

            lock (_sseLock)
            {
                foreach (var client in _sseClients)
                {
                    try
                    {
                        client.OutputStream.Write(buffer, 0, buffer.Length);
                        client.OutputStream.Flush();
                    }
                    catch
                    {
                        toRemove.Add(client);
                    }
                }

                foreach (var client in toRemove)
                    _sseClients.Remove(client);
            }
        }

        private async Task ServeStaticFile(string path, HttpListenerResponse response)
        {
            if (path == "/") path = "/index.html";

            string filePath = Path.Combine(_wwwRoot, path.TrimStart('/'));

            if (!File.Exists(filePath))
            {
                // Try embedded content
                string content = GetEmbeddedContent(path);
                if (content != null)
                {
                    response.ContentType = GetContentType(path);
                    byte[] buffer = Encoding.UTF8.GetBytes(content);
                    await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                    return;
                }

                response.StatusCode = 404;
                byte[] notFound = Encoding.UTF8.GetBytes("Not Found");
                await response.OutputStream.WriteAsync(notFound, 0, notFound.Length);
                return;
            }

            response.ContentType = GetContentType(path);
            byte[] fileContent = File.ReadAllBytes(filePath);
            await response.OutputStream.WriteAsync(fileContent, 0, fileContent.Length);
        }

        private string GetContentType(string path)
        {
            string ext = Path.GetExtension(path).ToLower();
            return ext switch
            {
                ".html" => "text/html",
                ".css" => "text/css",
                ".js" => "application/javascript",
                ".json" => "application/json",
                ".png" => "image/png",
                ".jpg" => "image/jpeg",
                ".svg" => "image/svg+xml",
                ".ico" => "image/x-icon",
                _ => "text/plain"
            };
        }

        private string GetEmbeddedContent(string path)
        {
            // Return embedded HTML/CSS/JS as fallback
            return path switch
            {
                "/index.html" => EmbeddedContent.IndexHtml,
                "/style.css" => EmbeddedContent.StyleCss,
                "/app.js" => EmbeddedContent.AppJs,
                _ => null
            };
        }
    }
}
