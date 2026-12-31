using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;
using DiskGuardian.PE.Services;

namespace DiskGuardian.PE.ViewModels
{
    public class WinpeBuilderViewModel : ViewModelBase
    {
        private readonly WinpeService _winpeService;
        private ObservableCollection<string> _usbDrives = new();
        private string? _selectedUsbDrive;
        private bool _isUsbMode = true;
        private bool _isIsoMode = false;
        
        private bool _injectDrivers = true;
        private bool _autoStartApp = true;
        private bool _enableNetwork = false;
        
        private string _isoOutputPath = @"C:\DiskGuardian_Recovery.iso";
        private string _sourceWimPath = string.Empty;
        private bool _eraseWarningChecked;
        private bool _isBuilding;
        
        private int _buildProgress;
        private string _statusText = "Ready to build WinPE media";
        private ObservableCollection<string> _logLines = new ObservableCollection<string>();

        private CancellationTokenSource? _cts;

        public ObservableCollection<string> UsbDrives
        {
            get => _usbDrives;
            set { _usbDrives = value; OnPropertyChanged(); }
        }

        public string? SelectedUsbDrive
        {
            get => _selectedUsbDrive;
            set { _selectedUsbDrive = value; OnPropertyChanged(); }
        }

        public bool IsUsbMode
        {
            get => _isUsbMode;
            set
            {
                if (_isUsbMode != value)
                {
                    _isUsbMode = value;
                    _isIsoMode = !value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsIsoMode));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool IsIsoMode
        {
            get => _isIsoMode;
            set
            {
                if (_isIsoMode != value)
                {
                    _isIsoMode = value;
                    _isUsbMode = !value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsUsbMode));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool InjectDrivers
        {
            get => _injectDrivers;
            set { _injectDrivers = value; OnPropertyChanged(); }
        }

        public bool AutoStartApp
        {
            get => _autoStartApp;
            set { _autoStartApp = value; OnPropertyChanged(); }
        }

        public bool EnableNetwork
        {
            get => _enableNetwork;
            set { _enableNetwork = value; OnPropertyChanged(); }
        }

        public string IsoOutputPath
        {
            get => _isoOutputPath;
            set { _isoOutputPath = value; OnPropertyChanged(); }
        }

        public string SourceWimPath
        {
            get => _sourceWimPath;
            set 
            { 
                _sourceWimPath = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsWimFound));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsWimFound => File.Exists(SourceWimPath);

        public bool EraseWarningChecked
        {
            get => _eraseWarningChecked;
            set
            {
                _eraseWarningChecked = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsBuilding
        {
            get => _isBuilding;
            set
            {
                _isBuilding = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotBuilding));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsNotBuilding => !IsBuilding;

        public int BuildProgress
        {
            get => _buildProgress;
            set
            {
                _buildProgress = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BuildProgressValue));
                OnPropertyChanged(nameof(BuildRemainingProgress));
            }
        }

        public double BuildProgressValue => BuildProgress;
        public double BuildRemainingProgress => Math.Max(0.01, 100 - BuildProgress);

        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        public ObservableCollection<string> LogLines
        {
            get => _logLines;
            set { _logLines = value; OnPropertyChanged(); }
        }

        public ICommand StartBuildCommand { get; }
        public ICommand CancelBuildCommand { get; }
        public ICommand BrowseWimCommand { get; }

        public WinpeBuilderViewModel()
        {
            _winpeService = new WinpeService();
            LoadUsbDrives();
            AutoDetectWim();

            StartBuildCommand = new RelayCommand(async o => await StartBuildAsync(), o => CanBuild);
            CancelBuildCommand = new RelayCommand(o => CancelBuild(), o => IsBuilding);
            BrowseWimCommand = new RelayCommand(o => BrowseWim(), o => IsNotBuilding);
        }

        private void AutoDetectWim()
        {
            // 1. Check recovery path
            string defaultWim = @"C:\Windows\System32\Recovery\winre.wim";
            if (File.Exists(defaultWim))
            {
                SourceWimPath = defaultWim;
                return;
            }

            // 2. Scan drive roots for sources\boot.wim
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady)
                {
                    string bootWim = Path.Combine(drive.Name, "sources", "boot.wim");
                    if (File.Exists(bootWim))
                    {
                        SourceWimPath = bootWim;
                        return;
                    }
                }
            }

            // Default placeholder if not found
            SourceWimPath = @"C:\Recovery_Source\winre.wim";
        }

        private void BrowseWim()
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "WIM Image Files (*.wim)|*.wim|All Files (*.*)|*.*",
                Title = "Select Base Windows PE or Recovery WIM File"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                SourceWimPath = openFileDialog.FileName;
            }
        }

        private void LoadUsbDrives()
        {
            var drives = new ObservableCollection<string>();
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB'"))
                {
                    foreach (ManagementObject drive in searcher.Get())
                    {
                        string model = drive["Model"]?.ToString() ?? "Generic USB Drive";
                        long size = 0;
                        if (drive["Size"] != null) long.TryParse(drive["Size"].ToString(), out size);
                        double sizeGb = size / 1024.0 / 1024.0 / 1024.0;
                        
                        drives.Add($"{model} ({sizeGb:F1} GB)");
                    }
                }
            }
            catch (Exception)
            {
                StatusText = "USB drive detection failed.";
            }

            UsbDrives = drives;
            if (UsbDrives.Count > 0)
            {
                SelectedUsbDrive = UsbDrives[0];
            }
            else
            {
                SelectedUsbDrive = string.Empty;
            }
        }

        public bool CanBuild
        {
            get
            {
                if (IsBuilding) return false;
                if (!IsWimFound) return false;
                if (IsUsbMode && SelectedUsbDrive == null) return false;
                if (IsUsbMode && !EraseWarningChecked) return false; // Force safety warning check for USB
                return true;
            }
        }

        private void Log(string message)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            LogLines.Add($"[{time}] {message}");
        }

        private async Task StartBuildAsync()
        {
            IsBuilding = true;
            BuildProgress = 0;
            StatusText = "Initializing...";
            LogLines.Clear();

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            var progress = new Progress<int>(p => { BuildProgress = p; });
            Action<string> logCallback = msg => { Log(msg); };

            try
            {
                string outputTarget = IsUsbMode ? (SelectedUsbDrive ?? string.Empty) : IsoOutputPath;

                bool success = await _winpeService.BuildWinpeAsync(
                    SourceWimPath,
                    outputTarget,
                    IsUsbMode,
                    InjectDrivers,
                    AutoStartApp,
                    EnableNetwork,
                    progress,
                    logCallback,
                    token);

                if (success)
                {
                    StatusText = "WinPE Recovery Media created successfully!";
                    MessageBox.Show("WinPE Recovery Media build completed successfully.", 
                        "Build Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    StatusText = "WinPE Recovery Media compilation failed.";
                    MessageBox.Show("Failed to build WinPE recovery media. Please check terminal logs.", 
                        "Build Failure", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (OperationCanceledException)
            {
                StatusText = "WinPE build aborted by user.";
                Log("Execution canceled. Cleaning up temporary folders...");
                BuildProgress = 0;
            }
            catch (Exception ex)
            {
                StatusText = $"WinPE Build failed: {ex.Message}";
                Log($"Fatal Error: {ex.Message}");
            }
            finally
            {
                IsBuilding = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        private void CancelBuild()
        {
            _cts?.Cancel();
        }
    }
}
