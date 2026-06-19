using System.Collections.Generic;
using System.Linq;
using DiskGuardian.Models;
using DiskGuardian.MVVM;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class DashboardViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private List<DiskInfo> _disks = new();

        public List<DiskInfo> Disks
        {
            get => _disks;
            private set => SetProperty(ref _disks, value);
        }

        // Summary Statistics properties
        public int SsdCount => Disks.Count(d => d.Type == "SSD");
        public string SsdTotalCapacity => FormatCapacity(Disks.Where(d => d.Type == "SSD").Sum(d => d.SizeBytes));
        public int SsdAvgHealth => SsdCount > 0 ? (int)Disks.Where(d => d.Type == "SSD").Average(d => d.HealthScore) : 0;

        public int HddCount => Disks.Count(d => d.Type == "HDD");
        public string HddTotalCapacity => FormatCapacity(Disks.Where(d => d.Type == "HDD").Sum(d => d.SizeBytes));
        public int HddAvgHealth => HddCount > 0 ? (int)Disks.Where(d => d.Type == "HDD").Average(d => d.HealthScore) : 0;

        public int NvmeCount => Disks.Count(d => d.Type == "NVMe");
        public string NvmeTotalCapacity => FormatCapacity(Disks.Where(d => d.Type == "NVMe").Sum(d => d.SizeBytes));
        public int NvmeAvgHealth => NvmeCount > 0 ? (int)Disks.Where(d => d.Type == "NVMe").Average(d => d.HealthScore) : 0;

        public int UsbCount => Disks.Count(d => d.Type == "USB");
        public string UsbTotalCapacity => FormatCapacity(Disks.Where(d => d.Type == "USB").Sum(d => d.SizeBytes));

        public int TotalDeviceCount => Disks.Count;
        public string CapacitySummaryText => $"{FormatCapacityTB(Disks.Sum(d => d.UsedBytes))} / {FormatCapacityTB(Disks.Sum(d => d.SizeBytes))} TB";

        public int OverallHealthScore => Disks.Count > 0 ? (int)Disks.Average(d => d.HealthScore) : 100;
        public int SMARTScore => Disks.Count > 0 ? (int)Disks.Average(d => d.HealthScore) : 100;
        public int TempScore => 100 - (Disks.Count > 0 ? (int)Disks.Average(d => d.Temperature) : 35);
        public int AvgTemperature => Disks.Count > 0 ? (int)Disks.Average(d => d.Temperature) : 35;

        public string ScanningStatusText => $"Last scanned: Just now • {TotalDeviceCount} drives connected • All systems functional";

        // Custom Progress Helper Properties
        public double OverallHealthScoreValue => System.Math.Max(0.01, OverallHealthScore);
        public double OverallHealthRemaining => System.Math.Max(0.01, 100 - OverallHealthScoreValue);
        
        public double SMARTScoreValue => System.Math.Max(0.01, SMARTScore);
        public double SMARTRemaining => System.Math.Max(0.01, 100 - SMARTScoreValue);

        public double TempScoreValue => System.Math.Max(0.01, TempScore);
        public double TempRemaining => System.Math.Max(0.01, 100 - TempScoreValue);

        public DashboardViewModel()
        {
            _diskService = new DiskService();
            LoadData();
        }

        public void LoadData()
        {
            Disks = _diskService.GetDisks();
            OnPropertyChanged(string.Empty); // Refresh all property bindings
        }

        private string FormatCapacity(long bytes)
        {
            double gb = bytes / (1024.0 * 1024.0 * 1024.0);
            if (gb >= 1000)
            {
                return $"{gb / 1024.0:F1} TB";
            }
            return $"{gb:F0} GB";
        }

        private string FormatCapacityTB(long bytes)
        {
            return $"{bytes / (1024.0 * 1024.0 * 1024.0 * 1024.0):F2}";
        }
    }
}
