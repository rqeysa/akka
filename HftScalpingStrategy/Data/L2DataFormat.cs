// L2 Data Format Specification and Models
// Defines the canonical format for Level 2 order book historical data

using System;
using System.Collections.Generic;

namespace HftScalpingStrategy.Data
{
    /// <summary>
    /// Type of L2 data record
    /// </summary>
    public enum L2RecordType
    {
        /// <summary>Full order book snapshot - replaces entire book</summary>
        Snapshot = 0,
        /// <summary>Incremental update - modifies specific levels</summary>
        Delta = 1,
        /// <summary>Trade execution (for reference, not used in signals)</summary>
        Trade = 2
    }

    /// <summary>
    /// Side of the order book
    /// </summary>
    public enum BookSide
    {
        Bid = 0,
        Ask = 1
    }

    /// <summary>
    /// Single price level in the order book
    /// </summary>
    public class L2Level
    {
        /// <summary>Price at this level (decimal, e.g., 50000.01)</summary>
        public decimal Price { get; set; }

        /// <summary>Total quantity at this level</summary>
        public decimal Quantity { get; set; }

        /// <summary>Number of orders at this level (optional, default 1)</summary>
        public int OrderCount { get; set; } = 1;

        public L2Level() { }

        public L2Level(decimal price, decimal quantity, int orderCount = 1)
        {
            Price = price;
            Quantity = quantity;
            OrderCount = orderCount;
        }

        public L2Level Clone() => new L2Level(Price, Quantity, OrderCount);

        public override string ToString() => $"{Price:F8}x{Quantity:F4}({OrderCount})";
    }

    /// <summary>
    /// Single L2 data record (one row in CSV/JSONL)
    ///
    /// CSV Format:
    /// timestamp_ms,sequence,record_type,symbol,side,price,quantity,order_count
    ///
    /// For snapshots, multiple rows with same timestamp+sequence form one snapshot.
    /// For deltas, each row is an independent update (quantity=0 means level removed).
    /// </summary>
    public class L2Record
    {
        /// <summary>Unix timestamp in milliseconds (UTC)</summary>
        public long TimestampMs { get; set; }

        /// <summary>Exchange sequence number (monotonically increasing)</summary>
        public long Sequence { get; set; }

        /// <summary>Type of record: Snapshot, Delta, or Trade</summary>
        public L2RecordType RecordType { get; set; }

        /// <summary>Trading symbol (e.g., "BTCUSD")</summary>
        public string Symbol { get; set; }

        /// <summary>Book side: Bid or Ask</summary>
        public BookSide Side { get; set; }

        /// <summary>Price level</summary>
        public decimal Price { get; set; }

        /// <summary>Quantity (0 = remove level for deltas)</summary>
        public decimal Quantity { get; set; }

        /// <summary>Number of orders at this level</summary>
        public int OrderCount { get; set; } = 1;

        /// <summary>Local receive timestamp (for latency analysis)</summary>
        public long LocalTimestampMs { get; set; }

        public L2Record() { }

        public L2Record(long timestampMs, long sequence, L2RecordType recordType,
            string symbol, BookSide side, decimal price, decimal quantity, int orderCount = 1)
        {
            TimestampMs = timestampMs;
            Sequence = sequence;
            RecordType = recordType;
            Symbol = symbol;
            Side = side;
            Price = price;
            Quantity = quantity;
            OrderCount = orderCount;
            LocalTimestampMs = timestampMs; // Default to exchange time
        }

        /// <summary>
        /// Parse from CSV line
        /// Format: timestamp_ms,sequence,record_type,symbol,side,price,quantity,order_count[,local_timestamp_ms]
        /// </summary>
        public static L2Record FromCsv(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;

            var parts = line.Split(',');
            if (parts.Length < 8) return null;

            try
            {
                var record = new L2Record
                {
                    TimestampMs = long.Parse(parts[0].Trim()),
                    Sequence = long.Parse(parts[1].Trim()),
                    RecordType = (L2RecordType)int.Parse(parts[2].Trim()),
                    Symbol = parts[3].Trim(),
                    Side = (BookSide)int.Parse(parts[4].Trim()),
                    Price = decimal.Parse(parts[5].Trim()),
                    Quantity = decimal.Parse(parts[6].Trim()),
                    OrderCount = int.Parse(parts[7].Trim())
                };

                record.LocalTimestampMs = parts.Length > 8
                    ? long.Parse(parts[8].Trim())
                    : record.TimestampMs;

                return record;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Serialize to CSV line
        /// </summary>
        public string ToCsv()
        {
            return $"{TimestampMs},{Sequence},{(int)RecordType},{Symbol},{(int)Side},{Price:F8},{Quantity:F8},{OrderCount},{LocalTimestampMs}";
        }

        /// <summary>
        /// Parse from JSON object (simple format)
        /// </summary>
        public static L2Record FromJson(string json)
        {
            // Simple JSON parsing without external libraries
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                var record = new L2Record();

                record.TimestampMs = ExtractJsonLong(json, "ts");
                record.Sequence = ExtractJsonLong(json, "seq");
                record.RecordType = (L2RecordType)ExtractJsonInt(json, "type");
                record.Symbol = ExtractJsonString(json, "sym");
                record.Side = (BookSide)ExtractJsonInt(json, "side");
                record.Price = ExtractJsonDecimal(json, "px");
                record.Quantity = ExtractJsonDecimal(json, "qty");
                record.OrderCount = ExtractJsonInt(json, "cnt", 1);
                record.LocalTimestampMs = ExtractJsonLong(json, "lts", record.TimestampMs);

                return record;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Serialize to JSON line
        /// </summary>
        public string ToJson()
        {
            return $"{{\"ts\":{TimestampMs},\"seq\":{Sequence},\"type\":{(int)RecordType}," +
                   $"\"sym\":\"{Symbol}\",\"side\":{(int)Side},\"px\":{Price:F8},\"qty\":{Quantity:F8}," +
                   $"\"cnt\":{OrderCount},\"lts\":{LocalTimestampMs}}}";
        }

        // Simple JSON extraction helpers (no external deps)
        private static long ExtractJsonLong(string json, string key, long defaultValue = 0)
        {
            var pattern = $"\"{key}\":";
            var idx = json.IndexOf(pattern);
            if (idx < 0) return defaultValue;
            idx += pattern.Length;
            var end = json.IndexOfAny(new[] { ',', '}' }, idx);
            if (end < 0) end = json.Length;
            return long.TryParse(json.Substring(idx, end - idx).Trim(), out var val) ? val : defaultValue;
        }

        private static int ExtractJsonInt(string json, string key, int defaultValue = 0)
        {
            return (int)ExtractJsonLong(json, key, defaultValue);
        }

        private static decimal ExtractJsonDecimal(string json, string key, decimal defaultValue = 0)
        {
            var pattern = $"\"{key}\":";
            var idx = json.IndexOf(pattern);
            if (idx < 0) return defaultValue;
            idx += pattern.Length;
            var end = json.IndexOfAny(new[] { ',', '}' }, idx);
            if (end < 0) end = json.Length;
            return decimal.TryParse(json.Substring(idx, end - idx).Trim(), out var val) ? val : defaultValue;
        }

        private static string ExtractJsonString(string json, string key, string defaultValue = "")
        {
            var pattern = $"\"{key}\":\"";
            var idx = json.IndexOf(pattern);
            if (idx < 0) return defaultValue;
            idx += pattern.Length;
            var end = json.IndexOf('"', idx);
            if (end < 0) return defaultValue;
            return json.Substring(idx, end - idx);
        }
    }

    /// <summary>
    /// Aggregated L2 event - groups records into logical events
    /// A snapshot event contains all levels; a delta event contains one update
    /// </summary>
    public class L2Event
    {
        /// <summary>Exchange timestamp of this event</summary>
        public long TimestampMs { get; set; }

        /// <summary>Sequence number</summary>
        public long Sequence { get; set; }

        /// <summary>Event type</summary>
        public L2RecordType EventType { get; set; }

        /// <summary>Symbol</summary>
        public string Symbol { get; set; }

        /// <summary>Bid levels (sorted by price descending)</summary>
        public List<L2Level> Bids { get; set; } = new List<L2Level>();

        /// <summary>Ask levels (sorted by price ascending)</summary>
        public List<L2Level> Asks { get; set; } = new List<L2Level>();

        /// <summary>Local receive timestamp</summary>
        public long LocalTimestampMs { get; set; }

        /// <summary>Whether this is a complete snapshot</summary>
        public bool IsSnapshot => EventType == L2RecordType.Snapshot;

        /// <summary>Best bid price</summary>
        public decimal BestBid => Bids.Count > 0 ? Bids[0].Price : 0;

        /// <summary>Best ask price</summary>
        public decimal BestAsk => Asks.Count > 0 ? Asks[0].Price : 0;

        /// <summary>Mid price</summary>
        public decimal MidPrice => (BestBid + BestAsk) / 2;

        /// <summary>Spread</summary>
        public decimal Spread => BestAsk - BestBid;
    }

    /// <summary>
    /// Full order book state at a point in time
    /// </summary>
    public class L2OrderBook
    {
        public string Symbol { get; set; }
        public decimal TickSize { get; set; }
        public long Timestamp { get; set; }
        public long Sequence { get; set; }
        public long LocalTimestamp { get; set; }

        private readonly SortedDictionary<decimal, L2Level> _bids =
            new SortedDictionary<decimal, L2Level>(Comparer<decimal>.Create((a, b) => b.CompareTo(a)));
        private readonly SortedDictionary<decimal, L2Level> _asks =
            new SortedDictionary<decimal, L2Level>();

        public IReadOnlyCollection<L2Level> Bids => _bids.Values;
        public IReadOnlyCollection<L2Level> Asks => _asks.Values;

        public decimal BestBid => _bids.Count > 0 ? _bids.Values.GetEnumerator().MoveNext() ? GetFirstBid().Price : 0 : 0;
        public decimal BestAsk => _asks.Count > 0 ? GetFirstAsk().Price : 0;
        public decimal MidPrice => (BestBid + BestAsk) / 2;
        public decimal Spread => BestAsk - BestBid;

        public L2OrderBook(string symbol, decimal tickSize)
        {
            Symbol = symbol;
            TickSize = tickSize;
        }

        private L2Level GetFirstBid()
        {
            foreach (var level in _bids.Values) return level;
            return null;
        }

        private L2Level GetFirstAsk()
        {
            foreach (var level in _asks.Values) return level;
            return null;
        }

        /// <summary>
        /// Apply an L2 event to update the book
        /// </summary>
        public void ApplyEvent(L2Event evt)
        {
            Timestamp = evt.TimestampMs;
            Sequence = evt.Sequence;
            LocalTimestamp = evt.LocalTimestampMs;

            if (evt.IsSnapshot)
            {
                // Full replacement
                _bids.Clear();
                _asks.Clear();

                foreach (var level in evt.Bids)
                    _bids[level.Price] = level.Clone();
                foreach (var level in evt.Asks)
                    _asks[level.Price] = level.Clone();
            }
            else
            {
                // Delta update
                foreach (var level in evt.Bids)
                {
                    if (level.Quantity <= 0)
                        _bids.Remove(level.Price);
                    else
                        _bids[level.Price] = level.Clone();
                }
                foreach (var level in evt.Asks)
                {
                    if (level.Quantity <= 0)
                        _asks.Remove(level.Price);
                    else
                        _asks[level.Price] = level.Clone();
                }
            }
        }

        /// <summary>
        /// Get top N bid levels
        /// </summary>
        public List<L2Level> GetTopBids(int n)
        {
            var result = new List<L2Level>();
            int count = 0;
            foreach (var level in _bids.Values)
            {
                if (count >= n) break;
                result.Add(level);
                count++;
            }
            return result;
        }

        /// <summary>
        /// Get top N ask levels
        /// </summary>
        public List<L2Level> GetTopAsks(int n)
        {
            var result = new List<L2Level>();
            int count = 0;
            foreach (var level in _asks.Values)
            {
                if (count >= n) break;
                result.Add(level);
                count++;
            }
            return result;
        }

        /// <summary>
        /// Clone the current order book state
        /// </summary>
        public L2OrderBook Clone()
        {
            var clone = new L2OrderBook(Symbol, TickSize)
            {
                Timestamp = Timestamp,
                Sequence = Sequence,
                LocalTimestamp = LocalTimestamp
            };
            foreach (var kvp in _bids)
                clone._bids[kvp.Key] = kvp.Value.Clone();
            foreach (var kvp in _asks)
                clone._asks[kvp.Key] = kvp.Value.Clone();
            return clone;
        }

        /// <summary>
        /// Check if book has enough depth for trading
        /// </summary>
        public bool HasMinimumDepth(int levels) => _bids.Count >= levels && _asks.Count >= levels;
    }
}
