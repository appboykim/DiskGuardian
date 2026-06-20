using System.Collections.Generic;

namespace DiskGuardian.Core.Models
{
    public class DiskInfo
    {
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string Interface { get; set; } = string.Empty; // NVMe, SATA, USB
        public string Firmware { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public long UsedBytes { get; set; }
        public int HealthScore { get; set; } = 100;
        public int Temperature { get; set; } = 35;
        public string Status { get; set; } = "OK"; // OK, Warning, Critical
        public string DeviceId { get; set; } = string.Empty; // \\.\PHYSICALDRIVE0
        public int Index { get; set; }
        public string Type { get; set; } = "SSD"; // SSD, HDD, NVMe, USB
        public bool IsRealDevice { get; set; } = true;
        public bool IsSystemDisk { get; set; }
        public bool IsRemovable { get; set; }
        public string DetectionSource { get; set; } = "WMI";
        
        public string UsedBytesText => $"{UsedBytes / (1024.0 * 1024.0 * 1024.0 * 1024.0):F2} TB";
        public string SizeBytesText => $"{SizeBytes / (1024.0 * 1024.0 * 1024.0 * 1024.0):F2} TB";
        public double CapacityPercent => SizeBytes > 0 ? System.Math.Max(0.01, ((double)UsedBytes / SizeBytes) * 100) : 0.01;
        public double CapacityRemaining => System.Math.Max(0.01, 100 - CapacityPercent);

        public List<PartitionInfo> Partitions { get; set; } = new List<PartitionInfo>();
        public List<SmartAttribute> SmartAttributes { get; set; } = new List<SmartAttribute>();
    }

    public class PartitionInfo
    {
        public string Name { get; set; } = string.Empty; // C:, D:
        public string Label { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public long FreeBytes { get; set; }
        public string FileSystem { get; set; } = "NTFS";
        public bool IsSystemVolume { get; set; }
        public bool IsBootPartition { get; set; }
        public bool IsActive { get; set; }       // bootable flag
        public string PartitionType { get; set; } = string.Empty; // GPT (EFI 시스템 파티션), GPT (데이터 파티션), etc.
        public string PartitionId { get; set; } = string.Empty;
        public string DiskIndex { get; set; } = string.Empty;

        public long UsedBytes => System.Math.Max(0, SizeBytes - FreeBytes);

        public string SizeBytesText => FormatBytes(SizeBytes);
        public string FreeBytesText => FormatBytes(FreeBytes);
        public string UsedBytesText => FormatBytes(UsedBytes);

        public string StatusText
        {
            get
            {
                if (IsBootPartition && IsActive) return "활성 & 부팅";
                if (IsBootPartition) return "부팅";
                if (IsSystemVolume) return "시스템";
                return "없음";
            }
        }

        public string PartitionTypeDisplay
        {
            get
            {
                if (!string.IsNullOrEmpty(PartitionType)) return PartitionType;
                if (IsBootPartition && FileSystem.Equals("FAT32", System.StringComparison.OrdinalIgnoreCase))
                    return "GPT (EFI 시스템 파티션)";
                if (IsSystemVolume) return "GPT (데이터 파티션)";
                return "GPT (데이터 파티션)";
            }
        }

        public string RowDotColor
        {
            get
            {
                if (IsBootPartition && FileSystem.Equals("FAT32", System.StringComparison.OrdinalIgnoreCase))
                    return "#00C853"; // EFI — green
                if (IsSystemVolume || IsBootPartition) return "#FF5252"; // system — red
                return "#00D9FF"; // data — accent
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024 * 1024)
                return $"{bytes / (1024.0 * 1024 * 1024 * 1024):F2} TB";
            if (bytes >= 1024L * 1024 * 1024)
                return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
            return $"{bytes / (1024.0 * 1024):F0} MB";
        }
    }

    public class SmartAttribute
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Current { get; set; }
        public int Worst { get; set; }
        public int Threshold { get; set; }
        public string RawValue { get; set; } = string.Empty;
        public string Status { get; set; } = "OK"; // OK, Warning, Critical
    }

    public class BenchmarkResult
    {
        public string DateText { get; set; } = string.Empty;
        public string DiskModel { get; set; } = string.Empty;
        public string SeqRead { get; set; } = string.Empty;
        public string SeqWrite { get; set; } = string.Empty;
        public string RanRead { get; set; } = string.Empty;
        public string RanWrite { get; set; } = string.Empty;
    }
}
