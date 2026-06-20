using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro.ViewModels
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
            LocalizationService.Instance.PropertyChanged += OnLocalizationChanged;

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
                LocalizationService.Instance.SetLanguage(_selectedLanguage);
                OnPropertyChanged();
                OnPropertyChanged(nameof(LicenseStatus));
                OnPropertyChanged(nameof(LicenseExpiry));
            }
        }

        public IReadOnlyList<string> Languages => LocalizationService.Instance.SupportedLanguages;

        public string AppVersion => $"DiskGuardian {CurrentVersion}";
        public string LicenseStatus => T("Settings.LocalInstallation");
        public string LicenseExpiry => T("Settings.NotEnforced");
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

            MessageBox.Show($"{T("Settings.SavedMessage")}\n{_settingsService.SettingsPath}",
                T("Settings.SavedTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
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
                        $"{T("Settings.NoManifest")}\n{T("Settings.PlaceManifest")}\n{_settingsService.UpdateManifestPath}",
                        T("Settings.UpdateTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!manifest.Channel.Equals(SelectedUpdateChannel, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        $"{T("Settings.ManifestChannelMismatch")}\n{manifest.Channel} != {SelectedUpdateChannel}",
                        T("Settings.UpdateTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string message = IsNewerVersion(manifest.Version, CurrentVersion)
                    ? $"{T("Settings.UpdateAvailable")} {manifest.Version}\n{T("Settings.ReleaseDate")} {manifest.ReleaseDate}\n{T("Settings.Download")} {manifest.DownloadUrl}\n\n{manifest.Notes}"
                    : $"{T("Settings.NoNewerRelease")}\n{T("Settings.Current")} {CurrentVersion}\n{T("Settings.Manifest")} {manifest.Version}";

                MessageBox.Show(message, T("Settings.UpdateTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"{T("Settings.UpdateFailed")} {ex.Message}", T("Settings.UpdateTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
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

        private static string T(string key) => LocalizationService.Instance.Translate(key);

        private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Item[]" || e.PropertyName == nameof(LocalizationService.Language))
            {
                OnPropertyChanged(nameof(LicenseStatus));
                OnPropertyChanged(nameof(LicenseExpiry));
            }
        }
    }
}
