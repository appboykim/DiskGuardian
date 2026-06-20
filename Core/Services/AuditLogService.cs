using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class AuditLogService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = false
        };

        private readonly string _logDirectory;
        private readonly string _logPath;

        public AuditLogService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            _logDirectory = Path.Combine(appData, "DiskGuardian", "Audit");
            _logPath = Path.Combine(_logDirectory, "audit.jsonl");
        }

        public string LogPath => _logPath;

        public IReadOnlyList<AuditLogEntry> ReadAll()
        {
            if (!File.Exists(_logPath))
            {
                return Array.Empty<AuditLogEntry>();
            }

            var entries = new List<AuditLogEntry>();
            foreach (string line in File.ReadLines(_logPath))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                try
                {
                    var entry = JsonSerializer.Deserialize<AuditLogEntry>(line, JsonOptions);
                    if (entry != null)
                    {
                        entries.Add(entry);
                    }
                }
                catch
                {
                    entries.Add(new AuditLogEntry
                    {
                        Timestamp = DateTime.UtcNow,
                        Level = "WARNING",
                        Source = "SYSTEM",
                        EventId = "0x10FF",
                        Description = "An unreadable audit log line was skipped.",
                        Operator = "SYSTEM"
                    });
                }
            }

            return entries;
        }

        public void Append(string level, string source, string eventId, string description, string operatorName = "Administrator")
        {
            Directory.CreateDirectory(_logDirectory);
            var entry = new AuditLogEntry
            {
                Timestamp = DateTime.UtcNow,
                Level = level,
                Source = source,
                EventId = eventId,
                Description = description,
                Operator = operatorName
            };

            string json = JsonSerializer.Serialize(entry, JsonOptions);
            File.AppendAllText(_logPath, json + Environment.NewLine, Encoding.UTF8);
        }

        public string ExportCsv(string? outputPath = null)
        {
            Directory.CreateDirectory(_logDirectory);
            outputPath ??= Path.Combine(_logDirectory, $"audit_export_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

            var builder = new StringBuilder();
            builder.AppendLine("Timestamp,Level,Source,EventId,Operator,Description");

            foreach (var entry in ReadAll().OrderBy(e => e.Timestamp))
            {
                builder.Append(Csv(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',');
                builder.Append(Csv(entry.Level)).Append(',');
                builder.Append(Csv(entry.Source)).Append(',');
                builder.Append(Csv(entry.EventId)).Append(',');
                builder.Append(Csv(entry.Operator)).Append(',');
                builder.AppendLine(Csv(entry.Description));
            }

            File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
            return outputPath;
        }

        public void Clear()
        {
            Directory.CreateDirectory(_logDirectory);
            File.WriteAllText(_logPath, string.Empty, Encoding.UTF8);
            Append("WARNING", "SYSTEM", "0x1099", "Security audit logs cleared by administrator.");
        }

        private static string Csv(string value)
        {
            return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }
    }
}
