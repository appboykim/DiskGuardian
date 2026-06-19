using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using DiskGuardian.Models;

namespace DiskGuardian.Services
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

                    var disk = new DiskInfo
                    {
                        Model = model,
                        SerialNumber = (drive["SerialNumber"]?.ToString() ?? string.Empty).Trim(),
                        Interface = interfaceType,
                        Firmware = drive["FirmwareRevision"]?.ToString() ?? string.Empty,
                        SizeBytes = sizeBytes,
                        UsedBytes = usedBytes,
                        HealthScore = GetHealthScore(pnpId),
                        Temperature = GetTemperature(pnpId),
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
                        SmartAttributes = GetSmartAttributes(pnpId)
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
                string partitionQuery = $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='\\\\\\\\.\\\\PHYSICALDRIVE{diskIndex}'}} WHERE AssocClass = Win32_DiskDriveToDiskPartition";
                using var partitionSearcher = new ManagementObjectSearcher(partitionQuery);

                foreach (ManagementObject partition in partitionSearcher.Get())
                {
                    string partitionId = partition["DeviceID"]?.ToString() ?? string.Empty;
                    bool isBootPartition = Convert.ToBoolean(partition["BootPartition"] ?? false);
                    long partitionSize = TryReadInt64(partition["Size"]);
                    bool hasLogicalDisk = false;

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

        private int GetHealthScore(string pnpDeviceId)
        {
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
                    return predictFailure ? 20 : 100;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SMART status read failure: {ex.Message}");
            }

            return 0;
        }

        private int GetTemperature(string pnpDeviceId)
        {
            var smartAttributes = GetSmartAttributes(pnpDeviceId);
            var temperature = smartAttributes.FirstOrDefault(a =>
                a.Id.Equals("C2", StringComparison.OrdinalIgnoreCase) ||
                a.Name.Contains("Temperature", StringComparison.OrdinalIgnoreCase));

            if (temperature != null)
            {
                string raw = new string(temperature.RawValue.TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(raw, out int temp))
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

                    for (int i = 2; i < vendorSpecific.Length - 12; i += 12)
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
                            rawValue |= ((long)vendorSpecific[i + 5 + r] << (r * 8));
                        }

                        int threshold = thresholds.Length > i + 3 ? thresholds[i + 3] : 0;
                        string status = threshold > 0 && current <= threshold ? "Critical" : "OK";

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

            return cleanInstance.Contains(cleanPnp, StringComparison.OrdinalIgnoreCase) ||
                   cleanPnp.Contains(cleanInstance.Replace("_0", string.Empty), StringComparison.OrdinalIgnoreCase);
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
