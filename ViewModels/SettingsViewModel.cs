using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Models;
using DiskGuardian.MVVM;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class SettingsViewModel : ViewModelBase
    {
        private readonly SettingsService _settingsService;

        private bool _protectSystemDisk = true;
        private bool _requireDoubleConfirmation = true;
        private bool _autoGenerateCertificates = true;

        private bool _isCelsius = true;
        private bool _isFahrenheit;

        private string _selectedRefreshInterval = "15 Seconds";
        private string _selectedUpdateChannel = "Stable Release";
        private string _selectedLanguage = "English (US)";

        private bool _isCheckingUpdates;

        public SettingsViewModel()
        {
            _settingsService = new SettingsService();
            LoadSettings();

            SaveSettingsCommand = new RelayCommand(o => SaveSettings());
            CheckForUpdatesCommand = new RelayCommand(async o => await CheckForUpdatesAsync(), o => !IsCheckingUpdates);
        }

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
            set
            {
                _isCheckingUpdates = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotCheckingUpdates));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsNotCheckingUpdates => !IsCheckingUpdates;

        public List<string> RefreshIntervals { get; } = new()
        {
            "5 Seconds",
            "15 Seconds",
            "30 Seconds",
            "Manual (Off)"
        };

        public List<string> UpdateChannels { get; } = new()
        {
            "Stable Release"
        };

        public string SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                _selectedLanguage = Languages.Contains(value) ? value : "English (US)";
                OnPropertyChanged();
            }
        }

        public List<string> Languages { get; } = new()
        {
            "English (US)",
            "한국어 (Korean)"
        };

        public string AppVersion => $"DiskGuardian {CurrentVersion}";
        public string LicenseStatus => "Local installation";
        public string LicenseExpiry => "Not enforced";
        public string LicenseHolder => Environment.UserName;

        public ICommand SaveSettingsCommand { get; }
        public ICommand CheckForUpdatesCommand { get; }

        private static string CurrentVersion =>
            Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

        private void LoadSettings()
        {
            GlobalSettings settings = _settingsService.Load();
            ProtectSystemDisk = settings.ProtectSystemDisk;
            RequireDoubleConfirmation = settings.RequireDoubleConfirmation;
            AutoGenerateCertificates = settings.AutoGenerateCertificates;
            IsCelsius = settings.IsCelsius;
            SelectedRefreshInterval = settings.SelectedRefreshInterval;
            SelectedUpdateChannel = settings.SelectedUpdateChannel;
            SelectedLanguage = settings.SelectedLanguage;
        }

        private void SaveSettings()
        {
            var settings = new GlobalSettings
            {
                ProtectSystemDisk = ProtectSystemDisk,
                RequireDoubleConfirmation = RequireDoubleConfirmation,
                AutoGenerateCertificates = AutoGenerateCertificates,
                IsCelsius = IsCelsius,
                SelectedRefreshInterval = SelectedRefreshInterval,
                SelectedUpdateChannel = SelectedUpdateChannel,
                SelectedLanguage = SelectedLanguage
            };

            _settingsService.Save(settings);

            MessageBox.Show($"Global settings saved to:\n{_settingsService.SettingsPath}",
                "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task CheckForUpdatesAsync()
        {
            IsCheckingUpdates = true;
            try
            {
                UpdateManifest? manifest = await Task.Run(() => _settingsService.ReadUpdateManifest());
                if (manifest == null)
                {
                    MessageBox.Show(
                        $"No update manifest is configured.\nPlace a deployment manifest at:\n{_settingsService.UpdateManifestPath}",
                        "Software Update", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!manifest.Channel.Equals(SelectedUpdateChannel, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        $"Configured update manifest is for '{manifest.Channel}', but selected channel is '{SelectedUpdateChannel}'.",
                        "Software Update", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string message = IsNewerVersion(manifest.Version, CurrentVersion)
                    ? $"Update available: {manifest.Version}\nRelease date: {manifest.ReleaseDate}\nDownload: {manifest.DownloadUrl}\n\n{manifest.Notes}"
                    : $"No newer release found in configured manifest.\nCurrent: {CurrentVersion}\nManifest: {manifest.Version}";

                MessageBox.Show(message, "Software Update", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Update check failed: {ex.Message}", "Software Update", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsCheckingUpdates = false;
            }
        }

        private static bool IsNewerVersion(string candidate, string current)
        {
            if (Version.TryParse(NormalizeVersion(candidate), out var candidateVersion) &&
                Version.TryParse(NormalizeVersion(current), out var currentVersion))
            {
                return candidateVersion > currentVersion;
            }

            return string.Compare(candidate, current, StringComparison.OrdinalIgnoreCase) > 0;
        }

        private static string NormalizeVersion(string version)
        {
            string normalized = version.Trim().TrimStart('v', 'V');
            int suffixIndex = normalized.IndexOfAny(new[] { '-', '+' });
            return suffixIndex >= 0 ? normalized[..suffixIndex] : normalized;
        }
    }
}
