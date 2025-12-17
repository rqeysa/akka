// L2 Data Loader and Parser
// Loads historical L2 data from CSV/JSONL files with streaming support

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HftScalpingStrategy.Data
{
    /// <summary>
    /// Data file format
    /// </summary>
    public enum L2FileFormat
    {
        Csv,
        JsonL,
        Auto // Detect from extension
    }

    /// <summary>
    /// Filter options for loading data
    /// </summary>
    public class L2LoadOptions
    {
        /// <summary>Symbol filter (null = all)</summary>
        public string Symbol { get; set; }

        /// <summary>Start timestamp filter (0 = no filter)</summary>
        public long StartTimestampMs { get; set; }

        /// <summary>End timestamp filter (0 = no filter)</summary>
        public long EndTimestampMs { get; set; }

        /// <summary>Maximum records to load (0 = no limit)</summary>
        public int MaxRecords { get; set; }

        /// <summary>File format (Auto = detect from extension)</summary>
        public L2FileFormat Format { get; set; } = L2FileFormat.Auto;

        /// <summary>Skip header row for CSV files</summary>
        public bool HasHeader { get; set; } = true;
    }

    /// <summary>
    /// Statistics about loaded data
    /// </summary>
    public class L2LoadStats
    {
        public int TotalRecords { get; set; }
        public int SnapshotRecords { get; set; }
        public int DeltaRecords { get; set; }
        public int TradeRecords { get; set; }
        public int ParseErrors { get; set; }
        public int FilteredOut { get; set; }
        public long FirstTimestamp { get; set; }
        public long LastTimestamp { get; set; }
        public long FirstSequence { get; set; }
        public long LastSequence { get; set; }
        public int SequenceGaps { get; set; }
        public List<(long expected, long got)> GapDetails { get; set; } = new List<(long, long)>();

        public TimeSpan Duration => TimeSpan.FromMilliseconds(LastTimestamp - FirstTimestamp);

        public override string ToString()
        {
            return $"Records: {TotalRecords} (Snap:{SnapshotRecords}, Delta:{DeltaRecords}, Trade:{TradeRecords})\n" +
                   $"Errors: {ParseErrors}, Filtered: {FilteredOut}\n" +
                   $"Time: {FirstTimestamp} - {LastTimestamp} ({Duration.TotalMinutes:F1} min)\n" +
                   $"Seq: {FirstSequence} - {LastSequence}, Gaps: {SequenceGaps}";
        }
    }

    /// <summary>
    /// Loads and parses L2 historical data files
    /// </summary>
    public class L2DataLoader
    {
        /// <summary>
        /// Load all records from a file
        /// </summary>
        public static List<L2Record> LoadFile(string filePath, L2LoadOptions options = null)
        {
            options = options ?? new L2LoadOptions();
            var records = new List<L2Record>();

            foreach (var record in StreamFile(filePath, options))
            {
                records.Add(record);
                if (options.MaxRecords > 0 && records.Count >= options.MaxRecords)
                    break;
            }

            return records;
        }

        /// <summary>
        /// Stream records from a file (memory efficient for large files)
        /// </summary>
        public static IEnumerable<L2Record> StreamFile(string filePath, L2LoadOptions options = null)
        {
            options = options ?? new L2LoadOptions();

            if (!File.Exists(filePath))
                throw new FileNotFoundException($"L2 data file not found: {filePath}");

            var format = options.Format;
            if (format == L2FileFormat.Auto)
            {
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                format = ext == ".jsonl" || ext == ".json" ? L2FileFormat.JsonL : L2FileFormat.Csv;
            }

            using (var reader = new StreamReader(filePath))
            {
                bool firstLine = true;

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();

                    // Skip header for CSV
                    if (firstLine)
                    {
                        firstLine = false;
                        if (format == L2FileFormat.Csv && options.HasHeader &&
                            (line.StartsWith("timestamp") || line.StartsWith("#")))
                            continue;
                    }

                    // Skip empty lines and comments
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                        continue;

                    // Parse record
                    var record = format == L2FileFormat.Csv
                        ? L2Record.FromCsv(line)
                        : L2Record.FromJson(line);

                    if (record == null)
                        continue;

                    // Apply filters
                    if (!string.IsNullOrEmpty(options.Symbol) && record.Symbol != options.Symbol)
                        continue;

                    if (options.StartTimestampMs > 0 && record.TimestampMs < options.StartTimestampMs)
                        continue;

                    if (options.EndTimestampMs > 0 && record.TimestampMs > options.EndTimestampMs)
                        continue;

                    yield return record;
                }
            }
        }

        /// <summary>
        /// Load file and return statistics
        /// </summary>
        public static (List<L2Record> records, L2LoadStats stats) LoadFileWithStats(
            string filePath, L2LoadOptions options = null)
        {
            options = options ?? new L2LoadOptions();
            var records = new List<L2Record>();
            var stats = new L2LoadStats();

            var format = options.Format;
            if (format == L2FileFormat.Auto)
            {
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                format = ext == ".jsonl" || ext == ".json" ? L2FileFormat.JsonL : L2FileFormat.Csv;
            }

            long lastSequence = -1;

            using (var reader = new StreamReader(filePath))
            {
                bool firstLine = true;
                int lineNum = 0;

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    lineNum++;

                    if (firstLine)
                    {
                        firstLine = false;
                        if (format == L2FileFormat.Csv && options.HasHeader &&
                            (line.StartsWith("timestamp") || line.StartsWith("#")))
                            continue;
                    }

                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                        continue;

                    var record = format == L2FileFormat.Csv
                        ? L2Record.FromCsv(line)
                        : L2Record.FromJson(line);

                    if (record == null)
                    {
                        stats.ParseErrors++;
                        continue;
                    }

                    // Apply filters
                    bool filtered = false;
                    if (!string.IsNullOrEmpty(options.Symbol) && record.Symbol != options.Symbol)
                        filtered = true;
                    if (options.StartTimestampMs > 0 && record.TimestampMs < options.StartTimestampMs)
                        filtered = true;
                    if (options.EndTimestampMs > 0 && record.TimestampMs > options.EndTimestampMs)
                        filtered = true;

                    if (filtered)
                    {
                        stats.FilteredOut++;
                        continue;
                    }

                    // Update stats
                    stats.TotalRecords++;

                    switch (record.RecordType)
                    {
                        case L2RecordType.Snapshot:
                            stats.SnapshotRecords++;
                            break;
                        case L2RecordType.Delta:
                            stats.DeltaRecords++;
                            break;
                        case L2RecordType.Trade:
                            stats.TradeRecords++;
                            break;
                    }

                    if (stats.FirstTimestamp == 0 || record.TimestampMs < stats.FirstTimestamp)
                        stats.FirstTimestamp = record.TimestampMs;
                    if (record.TimestampMs > stats.LastTimestamp)
                        stats.LastTimestamp = record.TimestampMs;

                    if (stats.FirstSequence == 0)
                        stats.FirstSequence = record.Sequence;
                    stats.LastSequence = record.Sequence;

                    // Check for sequence gaps
                    if (lastSequence >= 0 && record.Sequence != lastSequence + 1 &&
                        record.RecordType != L2RecordType.Snapshot)
                    {
                        stats.SequenceGaps++;
                        if (stats.GapDetails.Count < 100) // Limit stored gaps
                            stats.GapDetails.Add((lastSequence + 1, record.Sequence));
                    }
                    lastSequence = record.Sequence;

                    records.Add(record);

                    if (options.MaxRecords > 0 && records.Count >= options.MaxRecords)
                        break;
                }
            }

            return (records, stats);
        }

        /// <summary>
        /// Convert records to events (aggregate snapshots)
        /// </summary>
        public static List<L2Event> RecordsToEvents(IEnumerable<L2Record> records)
        {
            var events = new List<L2Event>();
            L2Event currentSnapshot = null;
            long currentSnapshotTs = -1;
            long currentSnapshotSeq = -1;

            foreach (var record in records)
            {
                if (record.RecordType == L2RecordType.Snapshot)
                {
                    // Check if this is part of an existing snapshot
                    if (currentSnapshot != null &&
                        record.TimestampMs == currentSnapshotTs &&
                        record.Sequence == currentSnapshotSeq)
                    {
                        // Add to existing snapshot
                        var level = new L2Level(record.Price, record.Quantity, record.OrderCount);
                        if (record.Side == BookSide.Bid)
                            currentSnapshot.Bids.Add(level);
                        else
                            currentSnapshot.Asks.Add(level);
                    }
                    else
                    {
                        // Finalize previous snapshot if exists
                        if (currentSnapshot != null)
                        {
                            SortEventLevels(currentSnapshot);
                            events.Add(currentSnapshot);
                        }

                        // Start new snapshot
                        currentSnapshot = new L2Event
                        {
                            TimestampMs = record.TimestampMs,
                            Sequence = record.Sequence,
                            EventType = L2RecordType.Snapshot,
                            Symbol = record.Symbol,
                            LocalTimestampMs = record.LocalTimestampMs
                        };
                        currentSnapshotTs = record.TimestampMs;
                        currentSnapshotSeq = record.Sequence;

                        var level = new L2Level(record.Price, record.Quantity, record.OrderCount);
                        if (record.Side == BookSide.Bid)
                            currentSnapshot.Bids.Add(level);
                        else
                            currentSnapshot.Asks.Add(level);
                    }
                }
                else if (record.RecordType == L2RecordType.Delta)
                {
                    // Finalize any pending snapshot
                    if (currentSnapshot != null)
                    {
                        SortEventLevels(currentSnapshot);
                        events.Add(currentSnapshot);
                        currentSnapshot = null;
                    }

                    // Create delta event
                    var deltaEvent = new L2Event
                    {
                        TimestampMs = record.TimestampMs,
                        Sequence = record.Sequence,
                        EventType = L2RecordType.Delta,
                        Symbol = record.Symbol,
                        LocalTimestampMs = record.LocalTimestampMs
                    };

                    var deltaLevel = new L2Level(record.Price, record.Quantity, record.OrderCount);
                    if (record.Side == BookSide.Bid)
                        deltaEvent.Bids.Add(deltaLevel);
                    else
                        deltaEvent.Asks.Add(deltaLevel);

                    events.Add(deltaEvent);
                }
                // Skip trade records for now
            }

            // Finalize last snapshot
            if (currentSnapshot != null)
            {
                SortEventLevels(currentSnapshot);
                events.Add(currentSnapshot);
            }

            return events;
        }

        private static void SortEventLevels(L2Event evt)
        {
            evt.Bids.Sort((a, b) => b.Price.CompareTo(a.Price)); // Descending
            evt.Asks.Sort((a, b) => a.Price.CompareTo(b.Price)); // Ascending
        }

        /// <summary>
        /// Save records to CSV file
        /// </summary>
        public static void SaveToCsv(IEnumerable<L2Record> records, string filePath, bool includeHeader = true)
        {
            using (var writer = new StreamWriter(filePath))
            {
                if (includeHeader)
                {
                    writer.WriteLine("timestamp_ms,sequence,record_type,symbol,side,price,quantity,order_count,local_timestamp_ms");
                }

                foreach (var record in records)
                {
                    writer.WriteLine(record.ToCsv());
                }
            }
        }

        /// <summary>
        /// Save records to JSONL file
        /// </summary>
        public static void SaveToJsonL(IEnumerable<L2Record> records, string filePath)
        {
            using (var writer = new StreamWriter(filePath))
            {
                foreach (var record in records)
                {
                    writer.WriteLine(record.ToJson());
                }
            }
        }

        /// <summary>
        /// Load multiple files and merge by timestamp
        /// </summary>
        public static List<L2Record> LoadAndMergeFiles(
            IEnumerable<string> filePaths, L2LoadOptions options = null)
        {
            var allRecords = new List<L2Record>();

            foreach (var path in filePaths)
            {
                allRecords.AddRange(LoadFile(path, options));
            }

            // Sort by timestamp, then sequence
            allRecords.Sort((a, b) =>
            {
                int cmp = a.TimestampMs.CompareTo(b.TimestampMs);
                return cmp != 0 ? cmp : a.Sequence.CompareTo(b.Sequence);
            });

            return allRecords;
        }
    }
}
