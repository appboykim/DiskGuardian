using System;

namespace DiskGuardian.Core.Models
{
    public class AuditLogEntry
    {
        public DateTime Timestamp { get; set; }
        public string Level { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string EventId { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Operator { get; set; } = string.Empty;
    }
}
