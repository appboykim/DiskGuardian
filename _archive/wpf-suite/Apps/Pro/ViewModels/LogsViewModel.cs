using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro.ViewModels
{
    public class LogsViewModel : ViewModelBase
    {
        private readonly AuditLogService _auditLogService;
        private List<AuditLogEntry> _allLogs = new();
        private ObservableCollection<AuditLogEntry> _filteredLogs = new();
        private AuditLogEntry? _selectedLog;
        private string _searchText = string.Empty;
        private string _selectedLevel = "ALL";
        private string _selectedSource = "ALL";

        public ObservableCollection<AuditLogEntry> FilteredLogs
        {
            get => _filteredLogs;
            set { _filteredLogs = value; OnPropertyChanged(); }
        }

        public AuditLogEntry? SelectedLog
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

        public List<string> Levels { get; } = new() { "ALL", "INFO", "WARNING", "ERROR", "CRITICAL" };
        public List<string> Sources { get; } = new() { "ALL", "SYSTEM", "SECURE ERASE", "NVME CENTER", "PARTITION", "CLONE CENTER", "WINPE BUILDER", "SSD TOOLBOX" };

        public ICommand ExportLogsCommand { get; }
        public ICommand ClearLogsCommand { get; }

        public LogsViewModel()
        {
            _auditLogService = new AuditLogService();
            LoadLogs();

            ExportLogsCommand = new RelayCommand(_ => ExportLogs());
            ClearLogsCommand = new RelayCommand(_ => ClearLogs());
        }

        private void LoadLogs()
        {
            _allLogs = _auditLogService.ReadAll().ToList();
            if (_allLogs.Count == 0)
            {
                _allLogs.Add(new AuditLogEntry
                {
                    Timestamp = DateTime.Now,
                    Level = "INFO",
                    Source = "SYSTEM",
                    EventId = "0x1000",
                    Description = $"No audit records found. Audit store path: {_auditLogService.LogPath}",
                    Operator = "SYSTEM"
                });
            }

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            var query = _allLogs.AsEnumerable();

            if (SelectedLevel != "ALL")
            {
                query = query.Where(l => l.Level.Equals(SelectedLevel, StringComparison.OrdinalIgnoreCase));
            }

            if (SelectedSource != "ALL")
            {
                query = query.Where(l => l.Source.Equals(SelectedSource, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                string searchLower = SearchText.ToLowerInvariant();
                query = query.Where(l =>
                    l.Description.ToLowerInvariant().Contains(searchLower) ||
                    l.EventId.ToLowerInvariant().Contains(searchLower) ||
                    l.Operator.ToLowerInvariant().Contains(searchLower) ||
                    l.Source.ToLowerInvariant().Contains(searchLower));
            }

            FilteredLogs = new ObservableCollection<AuditLogEntry>(query.OrderByDescending(l => l.Timestamp));
            SelectedLog = FilteredLogs.Count > 0 ? FilteredLogs[0] : null;
        }

        private void ExportLogs()
        {
            try
            {
                string path = _auditLogService.ExportCsv();
                MessageBox.Show($"Audit logs exported successfully:\n{path}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Audit log export failed: {ex.Message}", "Export Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearLogs()
        {
            var result = MessageBox.Show(
                "Warning: Clearing the audit logs is a security-sensitive operation. All historical logs will be permanently erased. Do you want to proceed?",
                "Confirm Audit Log Clear",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                _auditLogService.Clear();
                LoadLogs();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Audit log clear failed: {ex.Message}", "Clear Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
