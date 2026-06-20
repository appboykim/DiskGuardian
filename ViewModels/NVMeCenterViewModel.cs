using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Models;
using DiskGuardian.MVVM;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class NVMeCenterViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private readonly AuditLogService _auditLogService;
        private DiskInfo? _targetNvmeDisk;

        private string _controllerModel = "No NVMe controller detected";
        private string _controllerVendor = "Unknown";
        private string _nvmExpressVersion = "Unavailable";
        private string _pcieGen = "Unavailable";
        private string _namespaceId = "Unavailable";
        private string _sectorSize = "512 Bytes (Logical / Physical)";
        private string _lbaFormat = "LBA Format 0 (Supported)";
        private string _totalSectors = "Unavailable";

        public string ControllerModel => _controllerModel;
        public string ControllerVendor => _controllerVendor;
        public string NvmExpressVersion => _nvmExpressVersion;
        public string PCIeGen => _pcieGen;
        public string NamespaceId => _namespaceId;
        public string SectorSize => _sectorSize;
        public string LbaFormat => _lbaFormat;
        public string TotalSectors => _totalSectors;

        private bool _isSanitizing;
        private int _sanitizeProgress;
        private string _sanitizeSpeed = "Idle";
        private string _sanitizeStatusText = "Idle - awaiting verified NVMe target";
        private CancellationTokenSource? _cts;

        public bool IsSanitizing
        {
            get => _isSanitizing;
            private set
            {
                if (SetProperty(ref _isSanitizing, value))
                {
                    OnPropertyChanged(nameof(IsNotSanitizing));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool IsNotSanitizing => !IsSanitizing;

        public int SanitizeProgress
        {
            get => _sanitizeProgress;
            private set
            {
                if (SetProperty(ref _sanitizeProgress, value))
                {
                    OnPropertyChanged(nameof(SanitizeProgressValue));
                    OnPropertyChanged(nameof(SanitizeRemainingProgress));
                }
            }
        }

        public double SanitizeProgressValue => Math.Max(0.01, SanitizeProgress);
        public double SanitizeRemainingProgress => Math.Max(0.01, 100 - SanitizeProgressValue);

        public string SanitizeSpeed
        {
            get => _sanitizeSpeed;
            private set => SetProperty(ref _sanitizeSpeed, value);
        }

        public string SanitizeStatusText
        {
            get => _sanitizeStatusText;
            private set => SetProperty(ref _sanitizeStatusText, value);
        }

        public ICommand StartCryptoEraseCommand { get; }
        public ICommand StartBlockEraseCommand { get; }
        public ICommand CancelSanitizeCommand { get; }

        public NVMeCenterViewModel()
        {
            _diskService = new DiskService();
            _auditLogService = new AuditLogService();
            LoadControllerInfo();

            // Windows exposes Clear-Disk -Sanitize without a selectable sanitize method.
            StartCryptoEraseCommand = new RelayCommand(_ => RunSanitizeActual("Windows Sanitize"), _ => !IsSanitizing && _targetNvmeDisk != null);
            StartBlockEraseCommand = new RelayCommand(_ => RunSanitizeActual("Windows Sanitize"), _ => !IsSanitizing && _targetNvmeDisk != null);
            CancelSanitizeCommand = new RelayCommand(_ => CancelSanitize(), _ => IsSanitizing);
        }

        private void LoadControllerInfo()
        {
            var disks = _diskService.GetDisks();
            foreach (var disk in disks)
            {
                if ((disk.Type == "NVMe" || disk.Model.Contains("NVMe", StringComparison.OrdinalIgnoreCase)) &&
                    disk.IsRealDevice &&
                    !disk.IsSystemDisk)
                {
                    _targetNvmeDisk = disk;
                    _controllerModel = disk.Model;
                    _controllerVendor = ResolveVendor(disk.Model);
                    _nvmExpressVersion = "Detected by Windows storage stack";
                    _pcieGen = disk.Interface;
                    _namespaceId = $"Disk #{disk.Index}";
                    _sectorSize = "512 Bytes (Logical / Physical)";
                    _totalSectors = disk.SizeBytes > 0 ? $"{disk.SizeBytes / 512:N0} Sectors" : "Unavailable";
                    SanitizeStatusText = $"Ready - target disk {disk.Index} verified";

                    OnPropertyChanged(nameof(ControllerModel));
                    OnPropertyChanged(nameof(ControllerVendor));
                    OnPropertyChanged(nameof(NvmExpressVersion));
                    OnPropertyChanged(nameof(PCIeGen));
                    OnPropertyChanged(nameof(NamespaceId));
                    OnPropertyChanged(nameof(SectorSize));
                    OnPropertyChanged(nameof(TotalSectors));
                    return;
                }
            }

            SanitizeStatusText = "Blocked - no non-system NVMe target detected";
        }

        private void CancelSanitize()
        {
            _cts?.Cancel();
        }

        private async void RunSanitizeActual(string method)
        {
            if (_targetNvmeDisk == null)
            {
                return;
            }

            var eraseService = new EraseService();
            try
            {
                eraseService.ValidateDestructiveTarget(_targetNvmeDisk);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "System Protection Guard", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            IsSanitizing = true;
            SanitizeProgress = 0;
            SanitizeSpeed = "Running";
            SanitizeStatusText = $"Initializing {method} for disk {_targetNvmeDisk.Index}...";
            _cts = new CancellationTokenSource();
            Process? process = null;

            try
            {
                await Task.Delay(1000, _cts.Token);

                // Pre-check: verify Clear-Disk -Sanitize is available on this Windows version
                SanitizeStatusText = "Checking PowerShell cmdlet availability...";
                string checkOut;
                string checkErr;
                int checkExitCode;
                using (var checkProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"Get-Command Clear-Disk -ErrorAction Stop | Out-Null; Get-Disk -Number {_targetNvmeDisk.Index} | Select-Object -ExpandProperty IsOffline\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                })
                {
                    checkProcess.Start();
                    // Read stdout and stderr concurrently to prevent pipe deadlock
                    var stdoutTask = checkProcess.StandardOutput.ReadToEndAsync(_cts.Token);
                    var stderrTask = checkProcess.StandardError.ReadToEndAsync(_cts.Token);
                    await checkProcess.WaitForExitAsync(_cts.Token);
                    checkOut = await stdoutTask;
                    checkErr = await stderrTask;
                    checkExitCode = checkProcess.ExitCode;
                } // Dispose() called here — ExitCode already captured above

                if (checkExitCode != 0)
                {
                    throw new Exception($"Clear-Disk cmdlet is not available on this Windows version or the disk cannot be accessed. Detail: {checkErr.Trim()}");
                }

                if (checkOut.Trim().Equals("True", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception($"Disk {_targetNvmeDisk.Index} is offline. Bring it online before sanitizing.");
                }

                _auditLogService.Append(
                    "WARNING",
                    "NVME CENTER",
                    "0x2001",
                    $"NVMe sanitize started. Disk={_targetNvmeDisk.Index}, Model={_targetNvmeDisk.Model}, Method={method}.");

                string psArgs = $"-NoProfile -ExecutionPolicy Bypass -Command \"Clear-Disk -Number {_targetNvmeDisk.Index} -Sanitize -Confirm:$false\"";
                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = psArgs,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                var sanitizeErrorBuilder = new System.Text.StringBuilder();
                process.ErrorDataReceived  += (s, e) => { if (e.Data != null) sanitizeErrorBuilder.AppendLine(e.Data); };
                process.OutputDataReceived += (_, _) => { }; // drain stdout to prevent pipe deadlock

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                double progress = 0;
                while (!process.HasExited)
                {
                    _cts.Token.ThrowIfCancellationRequested();
                    progress = Math.Min(98, progress + 0.8);
                    SanitizeProgress = (int)progress;
                    SanitizeStatusText = $"{method} is running. Windows does not expose exact hardware progress.";
                    await Task.Delay(250, _cts.Token);
                }

                await process.WaitForExitAsync(_cts.Token);
                if (process.ExitCode != 0)
                {
                    throw new Exception($"PowerShell Clear-Disk failed: {sanitizeErrorBuilder.ToString().Trim()}");
                }

                SanitizeProgress = 100;
                SanitizeStatusText = "Complete - command successful";
                _auditLogService.Append(
                    "INFO",
                    "NVME CENTER",
                    "0x2002",
                    $"NVMe sanitize completed. Disk={_targetNvmeDisk.Index}, Model={_targetNvmeDisk.Model}.");
                MessageBox.Show(
                    $"NVMe sanitize completed successfully for disk {_targetNvmeDisk.Index}.",
                    "NVMe Command Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                try { process?.Kill(); } catch {}
                SanitizeStatusText = "Aborted - command cancelled by user";
                _auditLogService.Append(
                    "WARNING",
                    "NVME CENTER",
                    "0x2003",
                    $"NVMe sanitize cancelled. Disk={_targetNvmeDisk.Index}, Model={_targetNvmeDisk.Model}.");
                MessageBox.Show("NVMe Sanitize operation was aborted.", "Command Aborted", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                SanitizeStatusText = "Failed - error occurred";
                _auditLogService.Append(
                    "ERROR",
                    "NVME CENTER",
                    "0x2004",
                    $"NVMe sanitize failed. Disk={_targetNvmeDisk.Index}, Model={_targetNvmeDisk.Model}, Error={ex.Message}.");
                MessageBox.Show($"Command failed: {ex.Message}", "Hardware Command Failure", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                process?.Dispose();
                IsSanitizing = false;
                _cts = null;
                SanitizeSpeed = "Idle";
            }
        }

        private static string ResolveVendor(string model)
        {
            if (model.Contains("Samsung", StringComparison.OrdinalIgnoreCase))
            {
                return "Samsung";
            }

            if (model.Contains("WD", StringComparison.OrdinalIgnoreCase) ||
                model.Contains("Western", StringComparison.OrdinalIgnoreCase))
            {
                return "Western Digital";
            }

            if (model.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            {
                return "Intel";
            }

            return "Detected NVMe vendor";
        }
    }
}
