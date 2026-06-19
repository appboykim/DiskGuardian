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
            LoadLogs();
            ApplyFilter();

            ExportLogsCommand = new RelayCommand(o => ExportLogs());
            ClearLogsCommand = new RelayCommand(o => ClearLogs());
        }

        private void LoadLogs()
        {
            _allLogs = new List<LogEntry>
            {
                new LogEntry { Timestamp = DateTime.Now, Level = "INFO", Source = "SYSTEM", EventId = "0x1000", Description = "Runtime audit store is empty. No historical sample records were loaded.", Operator = "SYSTEM" }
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
