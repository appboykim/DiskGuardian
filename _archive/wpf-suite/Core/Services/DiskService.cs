using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class DiskService
    {
        private readonly string _systemDrive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System))?.TrimEnd('\\') ?? "C:";

        public List<DiskInfo> GetDisks()
        {
            var disks = new List<DiskInfo>();

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
                foreach (ManagementObject drive in searcher.Get())
                {
                    int index = Convert.ToInt32(drive["Index"] ?? 0);
                    string deviceId = drive["DeviceID"]?.ToString() ?? string.Empty;
                    string model = drive["Model"]?.ToString() ?? "Unknown Disk";
                    string interfaceType = drive["InterfaceType"]?.ToString() ?? "Unknown";
                    string mediaType = drive["MediaType"]?.ToString() ?? string.Empty;
                    string pnpId = drive["PNPDeviceID"]?.ToString() ?? string.Empty;
                    var partitions = GetPartitionsForDisk(index);
                    long sizeBytes = TryReadInt64(drive["Size"]);
                    long usedBytes = partitions.Count > 0
                        ? partitions.Sum(p => Math.Max(0, p.SizeBytes - p.FreeBytes))
                        : 0;

                    var smartAttrs = GetSmartAttributes(pnpId);
                    var disk = new DiskInfo
                    {
                        Model = model,
                        SerialNumber = (drive["SerialNumber"]?.ToString() ?? string.Empty).Trim(),
                        Interface = interfaceType,
                        Firmware = drive["FirmwareRevision"]?.ToString() ?? string.Empty,
                        SizeBytes = sizeBytes,
                        UsedBytes = usedBytes,
                        HealthScore = GetHealthScore(pnpId, smartAttrs),
                        Temperature = GetTemperature(smartAttrs),
                        Status = "OK",
                        DeviceId = deviceId,
                        Index = index,
                        Type = DetectDiskType(model, interfaceType, mediaType),
                        IsRealDevice = true,
                        IsSystemDisk = partitions.Any(p => p.IsSystemVolume || p.IsBootPartition),
                        IsRemovable = mediaType.Contains("removable", StringComparison.OrdinalIgnoreCase) ||
                                      interfaceType.Equals("USB", StringComparison.OrdinalIgnoreCase),
                        DetectionSource = "Win32_DiskDrive",
                        Partitions = partitions,
                        SmartAttributes = smartAttrs
                    };

                    if (disk.SmartAttributes.Any(a => a.Status == "Critical"))
                    {
                        disk.Status = "Critical";
                    }
                    else if (disk.SmartAttributes.Any(a => a.Status == "Warning"))
                    {
                        disk.Status = "Warning";
                    }

                    disks.Add(disk);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"WMI GetDisks failure: {ex.Message}");
            }

            return disks.OrderBy(d => d.Index).ToList();
        }

        private List<PartitionInfo> GetPartitionsForDisk(int diskIndex)
        {
            var partitions = new List<PartitionInfo>();

            try
            {
                // Use DiskIndex filter directly — ASSOCIATORS OF {Win32_DiskDrive} is unreliable
                // on some systems due to WMI path escaping inconsistencies.
                using var partitionSearcher = new ManagementObjectSearcher(
                    $"SELECT * FROM Win32_DiskPartition WHERE DiskIndex = {diskIndex}");

                foreach (ManagementObject partition in partitionSearcher.Get())
                {
                    string partitionId = partition["DeviceID"]?.ToString() ?? string.Empty;
                    bool isBootPartition = Convert.ToBoolean(partition["BootPartition"] ?? false);
                    long partitionSize = TryReadInt64(partition["Size"]);
                    bool hasLogicalDisk = false;

                    // Escape '#' and single-quotes for WQL string literal
                    string escapedPartitionId = partitionId.Replace("\\", "\\\\").Replace("'", "\\'");
                    string logicalQuery = $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{escapedPartitionId}'}} WHERE AssocClass = Win32_LogicalDiskToPartition";
                    using var logicalSearcher = new ManagementObjectSearcher(logicalQuery);

                    foreach (ManagementObject logicalDisk in logicalSearcher.Get())
                    {
                        hasLogicalDisk = true;
                        string name = logicalDisk["DeviceID"]?.ToString() ?? string.Empty;

                        partitions.Add(new PartitionInfo
                        {
                            Name = name,
                            Label = logicalDisk["VolumeName"]?.ToString() ?? string.Empty,
                            FileSystem = logicalDisk["FileSystem"]?.ToString() ?? string.Empty,
                            SizeBytes = TryReadInt64(logicalDisk["Size"]),
                            FreeBytes = TryReadInt64(logicalDisk["FreeSpace"]),
                            IsSystemVolume = name.Equals(_systemDrive, StringComparison.OrdinalIgnoreCase),
                            IsBootPartition = isBootPartition,
                            PartitionId = partitionId,
                            DiskIndex = diskIndex.ToString()
                        });
                    }

                    if (!hasLogicalDisk)
                    {
                        partitions.Add(new PartitionInfo
                        {
                            Name = partition["Name"]?.ToString() ?? partitionId,
                            Label = partition["Type"]?.ToString() ?? string.Empty,
                            FileSystem = string.Empty,
                            SizeBytes = partitionSize,
                            FreeBytes = 0,
                            IsSystemVolume = false,
                            IsBootPartition = isBootPartition,
                            PartitionId = partitionId,
                            DiskIndex = diskIndex.ToString()
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"WMI GetPartitionsForDisk failure: {ex.Message}");
            }

            return partitions;
        }

        private int GetHealthScore(string pnpDeviceId, List<SmartAttribute> attrs)
        {
            // When all attributes are Unavailable (e.g. NVMe with no threshold data), report 0 (unknown)
            // rather than 100 to avoid falsely indicating perfect health.
            bool allUnavailable = attrs.Count > 0 && attrs.All(a => a.Status == "Unavailable");
            if (allUnavailable) return 0;

            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM MSStorageDriver_FailurePredictStatus");
                foreach (ManagementObject status in searcher.Get())
                {
                    string instanceName = status["InstanceName"]?.ToString() ?? string.Empty;
                    if (!IsSmartInstanceForDisk(instanceName, pnpDeviceId))
                    {
                        continue;
                    }

                    bool predictFailure = Convert.ToBoolean(status["PredictFailure"] ?? false);
                    if (predictFailure) return 10;

                    // Compute a 0-100 score from SMART critical attributes
                    int critical = attrs.Count(a => a.Status == "Critical");
                    int warning  = attrs.Count(a => a.Status == "Warning");
                    int score = 100 - (critical * 30) - (warning * 10);
                    return Math.Max(0, Math.Min(100, score));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SMART status read failure: {ex.Message}");
            }

            return 0;
        }

        private int GetTemperature(List<SmartAttribute> smartAttributes)
        {
            var temperature = smartAttributes.FirstOrDefault(a =>
                a.Id.Equals("C2", StringComparison.OrdinalIgnoreCase) ||
                a.Name.Contains("Temperature", StringComparison.OrdinalIgnoreCase));

            if (temperature != null)
            {
                // RawValue may be decimal, hex (0x1e), or multi-token "30 45 C" — try each
                string rawStr = temperature.RawValue.Trim();
                int temp = 0;
                bool parsed = false;

                if (rawStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    parsed = int.TryParse(rawStr[2..], System.Globalization.NumberStyles.HexNumber, null, out temp);
                }
                else
                {
                    string firstToken = rawStr.Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries)[0];
                    parsed = int.TryParse(firstToken, out temp);
                }

                if (parsed && temp > 0 && temp < 128)
                {
                    return temp;
                }
            }

            return 0;
        }

        private List<SmartAttribute> GetSmartAttributes(string pnpDeviceId)
        {
            var attributes = new List<SmartAttribute>();

            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM MSStorageDriver_FailurePredictData");
                foreach (ManagementObject obj in searcher.Get())
                {
                    string instanceName = obj["InstanceName"]?.ToString() ?? string.Empty;
                    if (!IsSmartInstanceForDisk(instanceName, pnpDeviceId))
                    {
                        continue;
                    }

                    byte[] vendorSpecific = (byte[])obj["VendorSpecific"];
                    byte[] thresholds = GetSmartThresholds(instanceName);
                    bool hasThresholds = thresholds.Length > 0;

                    for (int i = 2; i + 11 < vendorSpecific.Length; i += 12)
                    {
                        int id = vendorSpecific[i];
                        if (id == 0)
                        {
                            continue;
                        }

                        int current = vendorSpecific[i + 3];
                        int worst = vendorSpecific[i + 4];
                        long rawValue = 0;

                        for (int r = 0; r < 6; r++)
                        {
                            if (i + 5 + r < vendorSpecific.Length)
                                rawValue |= ((long)vendorSpecific[i + 5 + r] << (r * 8));
                        }

                        int threshold = (hasThresholds && i + 3 < thresholds.Length) ? thresholds[i + 3] : 0;
                        string status = !hasThresholds ? "Unavailable"
                            : threshold > 0 && current <= threshold ? "Critical"
                            : "OK";

                        attributes.Add(new SmartAttribute
                        {
                            Id = id.ToString("X2"),
                            Name = GetSmartAttributeName(id),
                            Current = current,
                            Worst = worst,
                            Threshold = threshold,
                            RawValue = rawValue.ToString(),
                            Status = status
                        });
                    }

                    break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SMART attribute read failure: {ex.Message}");
            }

            return attributes;
        }

        private byte[] GetSmartThresholds(string instanceName)
        {
            try
            {
                string escapedInstance = instanceName.Replace("\\", "\\\\").Replace("'", "\\'");
                using var searcher = new ManagementObjectSearcher(@"root\wmi", $"SELECT * FROM MSStorageDriver_FailurePredictThresholds WHERE InstanceName='{escapedInstance}'");
                foreach (ManagementObject obj in searcher.Get())
                {
                    return (byte[])obj["VendorSpecific"];
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SMART threshold read failure: {ex.Message}");
            }

            return Array.Empty<byte>();
        }

        private static long TryReadInt64(object? value)
        {
            return value != null && long.TryParse(value.ToString(), out long result) ? result : 0;
        }

        private static string DetectDiskType(string model, string interfaceType, string mediaType)
        {
            if (model.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                interfaceType.Contains("NVMe", StringComparison.OrdinalIgnoreCase))
            {
                return "NVMe";
            }

            if (interfaceType.Equals("USB", StringComparison.OrdinalIgnoreCase))
            {
                return "USB";
            }

            if (mediaType.Contains("hard disk", StringComparison.OrdinalIgnoreCase) &&
                !model.Contains("SSD", StringComparison.OrdinalIgnoreCase))
            {
                return "HDD";
            }

            return "SSD";
        }

        private static bool IsSmartInstanceForDisk(string instanceName, string pnpDeviceId)
        {
            if (string.IsNullOrWhiteSpace(instanceName) || string.IsNullOrWhiteSpace(pnpDeviceId))
            {
                return false;
            }

            string cleanInstance = NormalizeDeviceId(instanceName);
            string cleanPnp = NormalizeDeviceId(pnpDeviceId);

            // Exact match first (most reliable)
            if (cleanInstance.Equals(cleanPnp, StringComparison.OrdinalIgnoreCase))
                return true;

            // WMI InstanceName often appends "_0" suffix — strip and retry
            string cleanInstanceNoSuffix = System.Text.RegularExpressions.Regex.Replace(cleanInstance, @"_\d+$", string.Empty);
            string cleanPnpNoSuffix      = System.Text.RegularExpressions.Regex.Replace(cleanPnp,      @"_\d+$", string.Empty);

            if (cleanInstanceNoSuffix.Equals(cleanPnpNoSuffix, StringComparison.OrdinalIgnoreCase))
                return true;

            // Last resort: one must fully contain the other (avoids partial collisions on RAID/USB adapters)
            int lenThreshold = Math.Min(cleanInstance.Length, cleanPnp.Length);
            if (lenThreshold < 8) return false; // IDs shorter than 8 chars are too ambiguous to substring-match

            return cleanInstance.Contains(cleanPnpNoSuffix, StringComparison.OrdinalIgnoreCase) ||
                   cleanPnp.Contains(cleanInstanceNoSuffix, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDeviceId(string value)
        {
            return value
                .Replace("\\", "_", StringComparison.Ordinal)
                .Replace("&", "_", StringComparison.Ordinal)
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToUpperInvariant();
        }

        private static string GetSmartAttributeName(int id)
        {
            return id switch
            {
                0x01 => "Read Error Rate",
                0x02 => "Throughput Performance",
                0x03 => "Spin-Up Time",
                0x05 => "Reallocated Sectors Count",
                0x07 => "Seek Error Rate",
                0x09 => "Power-On Hours",
                0x0A => "Spin Retry Count",
                0x0C => "Power Cycle Count",
                0xB8 => "End-to-End Error",
                0xBB => "Reported Uncorrectable Errors",
                0xBC => "Command Timeout",
                0xBD => "High Fly Writes",
                0xBE => "Airflow Temperature",
                0xC2 => "Temperature",
                0xC5 => "Current Pending Sector Count",
                0xC6 => "Offline Uncorrectable Sector Count",
                0xC7 => "UltraDMA CRC Error Count",
                0xE7 => "SSD Life Left / Wear Range Delta",
                0xF1 => "Total LBA Written",
                0xF2 => "Total LBA Read",
                _ => $"Vendor Specific (0x{id:X2})"
            };
        }
    }
}
