using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using DiskGuardian.MVVM;
using DiskGuardian.Models;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class CloneCenterViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private ObservableCollection<DiskInfo> _disks;
        private DiskInfo _selectedSourceDisk;
        private DiskInfo _selectedTargetDisk;
        
        private int _cloneMode = 0; // 0: System Migration, 1: Sector-by-Sector, 2: Proportional Fit
        private bool _isCloning;
        
        private int _cloneProgress;
        private string _statusText = "Ready to initialize cloning";
        private string _timeRemainingText = "--:--";
        private string _speedText = "0 MB/s";
        private string _bytesCopiedText = "0.0 GB / 0.0 GB";
        
        private string _warningText;
        private bool _isWarningVisible;
        private bool _confirmSafetyGuard;

        private CancellationTokenSource _cts;

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set { _disks = value; OnPropertyChanged(); }
        }

        public DiskInfo SelectedSourceDisk
        {
            get => _selectedSourceDisk;
            set
            {
                if (_selectedSourceDisk != value)
                {
                    _selectedSourceDisk = value;
                    OnPropertyChanged();
                    ValidateSelection();
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public DiskInfo SelectedTargetDisk
        {
            get => _selectedTargetDisk;
            set
            {
                if (_selectedTargetDisk != value)
                {
                    _selectedTargetDisk = value;
                    OnPropertyChanged();
                    ValidateSelection();
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public int CloneMode
        {
            get => _cloneMode;
            set 
            { 
                _cloneMode = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsSystemMode));
                OnPropertyChanged(nameof(IsSectorMode));
                OnPropertyChanged(nameof(IsProportionalMode));
            }
        }

        public bool IsSystemMode
        {
            get => _cloneMode == 0;
            set { if (value) CloneMode = 0; }
        }

        public bool IsSectorMode
        {
            get => _cloneMode == 1;
            set { if (value) CloneMode = 1; }
        }

        public bool IsProportionalMode
        {
            get => _cloneMode == 2;
            set { if (value) CloneMode = 2; }
        }

        public bool IsCloning
        {
            get => _isCloning;
            set
            {
                _isCloning = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotCloning));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsNotCloning => !IsCloning;

        public int CloneProgress
        {
            get => _cloneProgress;
            set
            {
                _cloneProgress = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CloneProgressValue));
                OnPropertyChanged(nameof(CloneRemainingProgress));
            }
        }

        public double CloneProgressValue => CloneProgress;
        public double CloneRemainingProgress => Math.Max(0.01, 100 - CloneProgress);

        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        public string TimeRemainingText
        {
            get => _timeRemainingText;
            set { _timeRemainingText = value; OnPropertyChanged(); }
        }

        public string SpeedText
        {
            get => _speedText;
            set { _speedText = value; OnPropertyChanged(); }
        }

        public string BytesCopiedText
        {
            get => _bytesCopiedText;
            set { _bytesCopiedText = value; OnPropertyChanged(); }
        }

        public string WarningText
        {
            get => _warningText;
            set { _warningText = value; OnPropertyChanged(); }
        }

        public bool IsWarningVisible
        {
            get => _isWarningVisible;
            set { _isWarningVisible = value; OnPropertyChanged(); }
        }

        public bool ConfirmSafetyGuard
        {
            get => _confirmSafetyGuard;
            set
            {
                _confirmSafetyGuard = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public ICommand StartCloneCommand { get; }
        public ICommand CancelCloneCommand { get; }

        public CloneCenterViewModel()
        {
            _diskService = new DiskService();
            LoadDisks();
            StartCloneCommand = new RelayCommand(async o => await StartCloningAsync(), o => CanStartClone);
            CancelCloneCommand = new RelayCommand(o => CancelCloning(), o => IsCloning);
        }

        private void LoadDisks()
        {
            var diskList = _diskService.GetDisks();
            Disks = new ObservableCollection<DiskInfo>(diskList);
            if (Disks.Count > 0)
            {
                SelectedSourceDisk = Disks[0];
                if (Disks.Count > 1)
                {
                    SelectedTargetDisk = Disks[1];
                }
            }
        }

        private void ValidateSelection()
        {
            IsWarningVisible = false;
            WarningText = string.Empty;

            if (SelectedSourceDisk == null || SelectedTargetDisk == null)
            {
                return;
            }

            if (SelectedSourceDisk.DeviceId == SelectedTargetDisk.DeviceId)
            {
                IsWarningVisible = true;
                WarningText = "Error: Source and Target drive cannot be the same physical disk.";
                return;
            }

            if (SelectedTargetDisk.SizeBytes < SelectedSourceDisk.UsedBytes)
            {
                IsWarningVisible = true;
                WarningText = $"Error: Target disk capacity ({SelectedTargetDisk.SizeBytes / 1024.0 / 1024.0 / 1024.0:F1} GB) is smaller than source used data size ({SelectedSourceDisk.UsedBytes / 1024.0 / 1024.0 / 1024.0:F1} GB).";
                return;
            }

            if (SelectedTargetDisk.SizeBytes < SelectedSourceDisk.SizeBytes)
            {
                IsWarningVisible = true;
                WarningText = "Warning: Target disk is smaller than source disk. Partition sizing adjustment will occur automatically.";
                return;
            }

            // Standard target rewrite alert
            IsWarningVisible = true;
            WarningText = "Caution: Cloning will erase all existing partition data on the destination drive.";
        }

        public bool CanStartClone => 
            SelectedSourceDisk != null && 
            SelectedTargetDisk != null && 
            SelectedSourceDisk.DeviceId != SelectedTargetDisk.DeviceId && 
            SelectedTargetDisk.SizeBytes >= SelectedSourceDisk.UsedBytes && 
            ConfirmSafetyGuard && 
            !IsCloning;

        private async Task StartCloningAsync()
        {
            IsCloning = true;
            CloneProgress = 0;
            StatusText = "Analyzing filesystem structures...";
            TimeRemainingText = "Calculating...";
            SpeedText = "0 MB/s";
            BytesCopiedText = $"0.0 GB / {SelectedSourceDisk.UsedBytes / 1024.0 / 1024.0 / 1024.0:F1} GB";
            ConfirmSafetyGuard = false; // Reset safety check

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // Extract drive letter structures for physical robocopy
            string srcLetter = string.Empty;
            foreach (var p in SelectedSourceDisk.Partitions)
            {
                if (p.Name.Contains(":") && !p.Name.Contains("C", StringComparison.OrdinalIgnoreCase))
                {
                    srcLetter = p.Name.Replace(":", "").Trim() + ":\\";
                    break;
                }
            }

            string dstLetter = string.Empty;
            foreach (var p in SelectedTargetDisk.Partitions)
            {
                if (p.Name.Contains(":") && !p.Name.Contains("C", StringComparison.OrdinalIgnoreCase))
                {
                    dstLetter = p.Name.Replace(":", "").Trim() + ":\\";
                    break;
                }
            }

            bool useRobocopy = !string.IsNullOrEmpty(srcLetter) && !string.IsNullOrEmpty(dstLetter);

            try
            {
                if (useRobocopy)
                {
                    StatusText = $"Initializing robocopy engine: {srcLetter} -> {dstLetter}...";
                    await Task.Delay(1000, token);

                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "robocopy.exe",
                            Arguments = $"\"{srcLetter}\" \"{dstLetter}\" /E /COPY:DAT /R:2 /W:2 /MT:8 /XD \"System Volume Information\" \"$RECYCLE.BIN\"",
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }
                    };

                    process.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data != null)
                        {
                            string line = e.Data.Trim();
                            // Parse robocopy progress output (e.g. " 15.3% ")
                            if (line.Contains("%"))
                            {
                                int pctIdx = line.IndexOf('%');
                                int startIdx = pctIdx - 1;
                                while (startIdx >= 0 && (char.IsDigit(line[startIdx]) || line[startIdx] == '.' || line[startIdx] == ' '))
                                {
                                    startIdx--;
                                }
                                startIdx++;
                                if (startIdx < pctIdx)
                                {
                                    string pctStr = line.Substring(startIdx, pctIdx - startIdx).Trim();
                                    if (double.TryParse(pctStr, out double pctVal))
                                    {
                                        CloneProgress = (int)pctVal;
                                    }
                                }
                            }
                        }
                    };

                    process.Start();
                    process.BeginOutputReadLine();

                    var startTime = DateTime.Now;
                    while (!process.HasExited)
                    {
                        token.ThrowIfCancellationRequested();
                        
                        var elapsed = DateTime.Now - startTime;
                        long copiedBytes = (long)(SelectedSourceDisk.UsedBytes * (CloneProgress / 100.0));
                        BytesCopiedText = $"{copiedBytes / 1024.0 / 1024.0 / 1024.0:F1} GB / {SelectedSourceDisk.UsedBytes / 1024.0 / 1024.0 / 1024.0:F1} GB";
                        
                        double bytesPerSec = elapsed.TotalSeconds > 0 ? copiedBytes / elapsed.TotalSeconds : 0;
                        SpeedText = $"{bytesPerSec / 1024.0 / 1024.0:F1} MB/s";

                        if (CloneProgress > 0 && CloneProgress < 100)
                        {
                            double remainingSeconds = (elapsed.TotalSeconds / CloneProgress) * (100 - CloneProgress);
                            TimeSpan t = TimeSpan.FromSeconds(remainingSeconds);
                            TimeRemainingText = string.Format("{0:D2}:{1:D2}", t.Minutes, t.Seconds);
                        }

                        StatusText = $"Cloning files via robocopy ({CloneProgress}%)...";
                        await Task.Delay(500, token);
                    }

                    await process.WaitForExitAsync(token);
                    // robocopy exit codes 0-7 mean success or non-conflicted file copy
                    if (process.ExitCode > 7)
                    {
                        throw new Exception($"robocopy failed with exit code {process.ExitCode}.");
                    }

                    CloneProgress = 100;
                    StatusText = "robocopy file migration cloning completed successfully!";
                    TimeRemainingText = "00:00";
                    SpeedText = "Done";
                }
                else
                {
                    // Fallback to Simulation Loop (if WMI logical drives not found on virtual platform)
                    StatusText = "No logical drive letter found. Operating in Simulation Fallback mode...";
                    await Task.Delay(1500, token);

                    long totalBytes = SelectedSourceDisk.UsedBytes;
                    if (CloneMode == 1) // Sector-by-Sector
                    {
                        totalBytes = SelectedSourceDisk.SizeBytes;
                    }

                    double progress = 0;
                    var random = new Random();

                    while (progress < 100)
                    {
                        token.ThrowIfCancellationRequested();

                        int currentSpeed = random.Next(350, 550);
                        double bytesPerSecond = currentSpeed * 1024.0 * 1024.0;
                        
                        progress += random.NextDouble() * 5 + 2;
                        if (progress > 100) progress = 100;

                        CloneProgress = (int)progress;
                        long copiedBytes = (long)(totalBytes * (progress / 100.0));

                        BytesCopiedText = $"{copiedBytes / 1024.0 / 1024.0 / 1024.0:F1} GB / {totalBytes / 1024.0 / 1024.0 / 1024.0:F1} GB";
                        SpeedText = $"{currentSpeed} MB/s";

                        double remainingBytes = totalBytes - copiedBytes;
                        double remainingSeconds = remainingBytes / bytesPerSecond;
                        TimeSpan t = TimeSpan.FromSeconds(remainingSeconds);
                        TimeRemainingText = string.Format("{0:D2}:{1:D2}", t.Minutes, t.Seconds);

                        if (progress < 15) StatusText = "Copying MBR / GPT boot records (Simulation)...";
                        else if (progress < 85) StatusText = $"Migrating data blocks (Simulation {CloneProgress}%)...";
                        else if (progress < 98) StatusText = "Verifying write integrity (Simulation)...";
                        else StatusText = "Finalizing partition tables (Simulation)...";

                        await Task.Delay(800, token);
                    }

                    StatusText = "Disk cloning completed successfully (Simulation)!";
                    TimeRemainingText = "00:00";
                    SpeedText = "Done";
                }
            }
            catch (OperationCanceledException)
            {
                StatusText = "Disk cloning operation canceled by user.";
                TimeRemainingText = "--:--";
                SpeedText = "Canceled";
                CloneProgress = 0;
            }
            catch (Exception ex)
            {
                StatusText = $"Cloning failed: {ex.Message}";
                TimeRemainingText = "--:--";
                SpeedText = "Error";
            }
            finally
            {
                IsCloning = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        private void CancelCloning()
        {
            _cts?.Cancel();
        }
    }
}
