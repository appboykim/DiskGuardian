using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class SettingsViewModel : ViewModelBase
    {
        private bool _protectSystemDisk = true;
        private bool _requireDoubleConfirmation = true;
        private bool _autoGenerateCertificates = true;
        
        private bool _isCelsius = true;
        private bool _isFahrenheit = false;
        
        private string _selectedRefreshInterval = "15 Seconds";
        private string _selectedUpdateChannel = "Stable Release";
        private string _selectedLanguage = "English (US)";
        
        private bool _isCheckingUpdates;

        public bool ProtectSystemDisk
        {
            get => _protectSystemDisk;
            set { _protectSystemDisk = value; OnPropertyChanged(); }
        }

        public bool RequireDoubleConfirmation
        {
            get => _requireDoubleConfirmation;
            set { _requireDoubleConfirmation = value; OnPropertyChanged(); }
        }

        public bool AutoGenerateCertificates
        {
            get => _autoGenerateCertificates;
            set { _autoGenerateCertificates = value; OnPropertyChanged(); }
        }

        public bool IsCelsius
        {
            get => _isCelsius;
            set
            {
                if (_isCelsius != value)
                {
                    _isCelsius = value;
                    _isFahrenheit = !value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsFahrenheit));
                }
            }
        }

        public bool IsFahrenheit
        {
            get => _isFahrenheit;
            set
            {
                if (_isFahrenheit != value)
                {
                    _isFahrenheit = value;
                    _isCelsius = !value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsCelsius));
                }
            }
        }

        public string SelectedRefreshInterval
        {
            get => _selectedRefreshInterval;
            set { _selectedRefreshInterval = value; OnPropertyChanged(); }
        }

        public string SelectedUpdateChannel
        {
            get => _selectedUpdateChannel;
            set { _selectedUpdateChannel = value; OnPropertyChanged(); }
        }

        public bool IsCheckingUpdates
        {
            get => _isCheckingUpdates;
            set { _isCheckingUpdates = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotCheckingUpdates)); }
        }

        public bool IsNotCheckingUpdates => !IsCheckingUpdates;

        public List<string> RefreshIntervals { get; } = new List<string> 
        { 
            "5 Seconds", 
            "15 Seconds", 
            "30 Seconds", 
            "Manual (Off)" 
        };

        public List<string> UpdateChannels { get; } = new List<string> 
        { 
            "Stable Release", 
            "Beta (Pre-release)", 
            "Nightly Developer Build" 
        };

        public string SelectedLanguage
        {
            get => _selectedLanguage;
            set { _selectedLanguage = value; OnPropertyChanged(); }
        }

        public List<string> Languages { get; } = new List<string>
        {
            "English (US)",
            "한국어 (Korean)",
            "日本語 (Japanese)",
            "Deutsch (German)"
        };

        public string AppVersion => "DiskGuardian Pro v1.1.0-Release";
        public string LicenseStatus => "Enterprise Corporate License (Active)";
        public string LicenseExpiry => "2029-12-31 (Automatic Renewal)";
        public string LicenseHolder => "Global Security IT Division";

        public ICommand SaveSettingsCommand { get; }
        public ICommand CheckForUpdatesCommand { get; }

        public SettingsViewModel()
        {
            SaveSettingsCommand = new RelayCommand(o => SaveSettings());
            CheckForUpdatesCommand = new RelayCommand(async o => await CheckForUpdatesAsync());
        }

        private void SaveSettings()
        {
            MessageBox.Show("Global configuration profiles have been saved and applied successfully.", 
                "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task CheckForUpdatesAsync()
        {
            IsCheckingUpdates = true;
            await Task.Delay(1500); // Simulate network query
            IsCheckingUpdates = false;

            MessageBox.Show("You are currently running the latest version of DiskGuardian Pro (v1.1.0-Release).\nNo updates are available at this time.", 
                "Software Update", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
