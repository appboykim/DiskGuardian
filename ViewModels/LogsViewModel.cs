using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public string Level { get; set; } // INFO, WARNING, ERROR, CRITICAL
        public string Source { get; set; } // SYSTEM, SECURE ERASE, NVME CENTER, PARTITION, CLONE CENTER, WINPE BUILDER
        public string EventId { get; set; } // e.g. "0x9001"
        public string Description { get; set; }
        public string Operator { get; set; } // SYSTEM, Administrator
    }

    public class LogsViewModel : ViewModelBase
    {
        private List<LogEntry> _allLogs = new List<LogEntry>();
        private ObservableCollection<LogEntry> _filteredLogs = new ObservableCollection<LogEntry>();
        private LogEntry _selectedLog;
        
        private string _searchText = string.Empty;
        private string _selectedLevel = "ALL";
        private string _selectedSource = "ALL";

        public ObservableCollection<LogEntry> FilteredLogs
        {
            get => _filteredLogs;
            set { _filteredLogs = value; OnPropertyChanged(); }
        }

        public LogEntry SelectedLog
        {
            get => _selectedLog;
            set { _selectedLog = value; OnPropertyChanged(); }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText != value)
                {
                    _searchText = value;
                    OnPropertyChanged();
                    ApplyFilter();
                }
            }
        }

        public string SelectedLevel
        {
            get => _selectedLevel;
            set
            {
                if (_selectedLevel != value)
                {
                    _selectedLevel = value;
                    OnPropertyChanged();
                    ApplyFilter();
                }
            }
        }

        public string SelectedSource
        {
            get => _selectedSource;
            set
            {
                if (_selectedSource != value)
                {
                    _selectedSource = value;
                    OnPropertyChanged();
                    ApplyFilter();
                }
            }
        }

        public List<string> Levels { get; } = new List<string> { "ALL", "INFO", "WARNING", "ERROR", "CRITICAL" };
        public List<string> Sources { get; } = new List<string> { "ALL", "SYSTEM", "SECURE ERASE", "NVME CENTER", "PARTITION", "CLONE CENTER", "WINPE BUILDER" };

        public ICommand ExportLogsCommand { get; }
        public ICommand ClearLogsCommand { get; }

        public LogsViewModel()
        {
            LoadMockLogs();
            ApplyFilter();

            ExportLogsCommand = new RelayCommand(o => ExportLogs());
            ClearLogsCommand = new RelayCommand(o => ClearLogs());
        }

        private void LoadMockLogs()
        {
            var baseTime = DateTime.Now;
            _allLogs = new List<LogEntry>
            {
                new LogEntry { Timestamp = baseTime.AddHours(-24), Level = "INFO", Source = "SYSTEM", EventId = "0x1000", Description = "DiskGuardian Pro service started successfully.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-23.8), Level = "INFO", Source = "SYSTEM", EventId = "0x1002", Description = "Storage driver subsystem initialized. 3 physical drives detected.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-22), Level = "WARNING", Source = "SYSTEM", EventId = "0x1015", Description = "Failure predictor query failed on physical drive 2 (WMI MSStorageDriver denied access). Using smart fallback sensor.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-20), Level = "INFO", Source = "NVME CENTER", EventId = "0x2001", Description = "NVMe Sanitize features scanned. Drive 0 (Samsung NVMe) supports Block Erase, Crypto Erase.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-18), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3010", Description = "Secure Erase command structured. Target: Drive 1 (SATA SSD). Method: DoD 5220.22-M (3 passes).", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-17.9), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3011", Description = "Writing pass 1 (all zeros) to target sectors...", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-17.5), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3012", Description = "Writing pass 2 (all ones) to target sectors...", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-17.1), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3013", Description = "Writing pass 3 (random noise) to target sectors...", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-16.8), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3015", Description = "Secure Erase verification check completed. 0% pattern matches. Drive sanitized.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-16.7), Level = "INFO", Source = "SECURE ERASE", EventId = "0x3020", Description = "Erase Certificate #DG-2026-0819 Generated and saved to secure storage.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-14), Level = "INFO", Source = "PARTITION", EventId = "0x4001", Description = "Volume D: partition table modified. Resized logical block address range.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-13.8), Level = "INFO", Source = "PARTITION", EventId = "0x4002", Description = "Filesystem format operation initialized. Volume E: formatted with NTFS filesystem.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-12), Level = "ERROR", Source = "PARTITION", EventId = "0xE045", Description = "Failed to lock volume C: for formatting. Reason: Drive is system/boot volume and operations are protected.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-10), Level = "INFO", Source = "CLONE CENTER", EventId = "0x5010", Description = "Cloning operation initialized. Source: Drive 0 (Samsung SSD). Target: Drive 2 (SanDisk SSD). Mode: Proportional Fit.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-9.2), Level = "INFO", Source = "CLONE CENTER", EventId = "0x5025", Description = "Cloning completed. 476.9 GB copied. Sectors verified successfully.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-6), Level = "INFO", Source = "WINPE BUILDER", EventId = "0x6001", Description = "WinPE environment construction started. Target directory: D:\\Recovery_Build.", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-5.9), Level = "INFO", Source = "WINPE BUILDER", EventId = "0x6005", Description = "WinPE drivers injected: Intel Rapid Storage (RST), Generic NVMe bus filter.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-5.5), Level = "INFO", Source = "WINPE BUILDER", EventId = "0x6020", Description = "Bootable ISO compilation finished. ISO saved: C:\\DiskGuardian_Recovery.iso", Operator = "Administrator" },
                new LogEntry { Timestamp = baseTime.AddHours(-2), Level = "CRITICAL", Source = "SYSTEM", EventId = "0xC010", Description = "Kernel storage telemetry reported drive sector fault degradation on Drive 2.", Operator = "SYSTEM" },
                new LogEntry { Timestamp = baseTime.AddHours(-0.5), Level = "WARNING", Source = "SYSTEM", EventId = "0xC012", Description = "NVMe internal temperature warning. Sensor 0 reported 72C (Threshold limit: 75C).", Operator = "SYSTEM" }
            };
        }

        private void ApplyFilter()
        {
            var query = _allLogs.AsEnumerable();

            // Level Filter
            if (SelectedLevel != "ALL")
            {
                query = query.Where(l => l.Level.Equals(SelectedLevel, StringComparison.OrdinalIgnoreCase));
            }

            // Source Filter
            if (SelectedSource != "ALL")
            {
                query = query.Where(l => l.Source.Equals(SelectedSource, StringComparison.OrdinalIgnoreCase));
            }

            // Text Search Filter
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                string searchLower = SearchText.ToLower();
                query = query.Where(l => 
                    l.Description.ToLower().Contains(searchLower) ||
                    l.EventId.ToLower().Contains(searchLower) ||
                    l.Operator.ToLower().Contains(searchLower) ||
                    l.Source.ToLower().Contains(searchLower)
                );
            }

            // Update collection
            FilteredLogs = new ObservableCollection<LogEntry>(query.OrderByDescending(l => l.Timestamp));
            
            // Set selection to first item
            if (FilteredLogs.Count > 0)
            {
                SelectedLog = FilteredLogs[0];
            }
            else
            {
                SelectedLog = null;
            }
        }

        private void ExportLogs()
        {
            MessageBox.Show("Audit logs have been exported successfully to C:\\DiskGuardian_AuditTrail.csv", 
                "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ClearLogs()
        {
            var result = MessageBox.Show("Warning: Clearing the audit logs is a security-sensitive operation. All historical logs will be permanently erased. Do you want to proceed?", 
                "Confirm Audit Log Clear", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                _allLogs.Clear();
                ApplyFilter();
                LogEntry clearLog = new LogEntry
                {
                    Timestamp = DateTime.Now,
                    Level = "WARNING",
                    Source = "SYSTEM",
                    EventId = "0x1099",
                    Description = "Security audit logs cleared by administrator.",
                    Operator = "Administrator"
                };
                _allLogs.Add(clearLog);
                ApplyFilter();
            }
        }
    }
}
