using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Models;
using DiskGuardian.MVVM;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class SsdToolboxViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private readonly AuditLogService _auditLogService;
        private DiskInfo? _targetSsdDisk;

        private int _lifeScore;
        private string _trimStatus = "Unavailable";
        private string _totalHostWrites = "Unavailable";
        private string _nandWrites = "Unavailable";
        private string _healthPredictionText = "No SSD/NVMe device detected";

        public int LifeScore => _lifeScore;
        public double LifePercentValue => Math.Max(0.01, LifeScore);
        public double LifeRemainingValue => Math.Max(0.01, 100 - LifePercentValue);
        public string TrimStatus => _trimStatus;
        public string TotalHostWrites => _totalHostWrites;
        public string NANDWrites => _nandWrites;
        public string HealthPredictionText => _healthPredictionText;

        private int _opPercent = 10;
        public int OpPercent
        {
            get => _opPercent;
            set
            {
                if (SetProperty(ref _opPercent, value))
                {
                    OnPropertyChanged(nameof(OpPercentValue));
                    OnPropertyChanged(nameof(OpRemainingPercentValue));
                    OnPropertyChanged(nameof(OpCapacityText));
                }
            }
        }

        public double OpPercentValue => Math.Max(0.01, OpPercent);
        public double OpRemainingPercentValue => Math.Max(0.01, 100 - OpPercent);
        public string OpCapacityText
        {
            get
            {
                if (_targetSsdDisk == null || _targetSsdDisk.SizeBytes <= 0)
                {
                    return "No verified target";
                }

                double totalGb = _targetSsdDisk.SizeBytes / 1024.0 / 1024.0 / 1024.0;
                return $"{totalGb * (OpPercent / 100.0):F1} GB allocated OP";
            }
        }

        private bool _isOptimizing;
        private int _optimizeProgress;
        private string _optimizeStatusText = "Optimization idle";
        private CancellationTokenSource? _cts;

        public bool IsOptimizing
        {
            get => _isOptimizing;
            private set
            {
                if (SetProperty(ref _isOptimizing, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public int OptimizeProgress
        {
            get => _optimizeProgress;
            private set
            {
                if (SetProperty(ref _optimizeProgress, value))
                {
                    OnPropertyChanged(nameof(OptimizeProgressValue));
                    OnPropertyChanged(nameof(OptimizeRemainingProgress));
                }
            }
        }

        public double OptimizeProgressValue => Math.Max(0.01, OptimizeProgress);
        public double OptimizeRemainingProgress => Math.Max(0.01, 100 - OptimizeProgressValue);

        public string OptimizeStatusText
        {
            get => _optimizeStatusText;
            private set => SetProperty(ref _optimizeStatusText, value);
        }

        public ICommand StartTrimCommand { get; }
        public ICommand ApplyOpCommand { get; }
        public ICommand IncreaseOpCommand { get; }
        public ICommand DecreaseOpCommand { get; }

        public SsdToolboxViewModel()
        {
            _diskService = new DiskService();
            _auditLogService = new AuditLogService();
            LoadSsdInfo();

            StartTrimCommand = new RelayCommand(_ => RunTrimOptimizationActual(), _ => !IsOptimizing && _targetSsdDisk != null);
            ApplyOpCommand = new RelayCommand(_ => ApplyOpConfigurationActual(), _ => !IsOptimizing && _targetSsdDisk != null);
            IncreaseOpCommand = new RelayCommand(_ => { if (OpPercent < 30) OpPercent += 5; });
            DecreaseOpCommand = new RelayCommand(_ => { if (OpPercent > 0) OpPercent -= 5; });
        }

        private void LoadSsdInfo()
        {
            var disks = _diskService.GetDisks();
            _targetSsdDisk = disks.FirstOrDefault(d => d.IsRealDevice && (d.Type == "SSD" || d.Type == "NVMe"));

            if (_targetSsdDisk == null)
            {
                OptimizeStatusText = "Blocked - no SSD/NVMe device detected";
                return;
            }

            _lifeScore = _targetSsdDisk.HealthScore;
            _trimStatus = _targetSsdDisk.Partitions.Any(p => !string.IsNullOrWhiteSpace(p.FileSystem)) ? "Volume detected" : "No mounted volume";
            _totalHostWrites = ResolveSmartRawValue("F1", "Total LBA Written");
            _nandWrites = ResolveSmartRawValue("F2", "Total LBA Read");
            _healthPredictionText = _lifeScore > 0 ? $"SMART health score: {_lifeScore}%" : "SMART health unavailable";
            OptimizeStatusText = $"Ready - target disk {_targetSsdDisk.Index} detected";

            OnPropertyChanged(nameof(LifeScore));
            OnPropertyChanged(nameof(LifePercentValue));
            OnPropertyChanged(nameof(LifeRemainingValue));
            OnPropertyChanged(nameof(TrimStatus));
            OnPropertyChanged(nameof(TotalHostWrites));
            OnPropertyChanged(nameof(NANDWrites));
            OnPropertyChanged(nameof(HealthPredictionText));
            OnPropertyChanged(nameof(OpCapacityText));
        }

        private async void RunTrimOptimizationActual()
        {
            if (_targetSsdDisk == null)
            {
                return;
            }

            string driveLetter = ResolveFirstDriveLetter(_targetSsdDisk);
            if (string.IsNullOrWhiteSpace(driveLetter))
            {
                MessageBox.Show("TRIM requires a mounted volume with a drive letter.", "No Target Volume", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            IsOptimizing = true;
            OptimizeProgress = 0;
            OptimizeStatusText = $"Initiating TRIM optimization on {driveLetter}:...";
            _cts = new CancellationTokenSource();
            Process? process = null;

            try
            {
                await Task.Delay(500, _cts.Token);
                _auditLogService.Append(
                    "INFO",
                    "SSD TOOLBOX",
                    "0x7001",
                    $"TRIM optimization started. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:.");

                string defragPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "defrag.exe");
                string trimFileName;
                string trimArguments;

                if (File.Exists(defragPath))
                {
                    trimFileName = defragPath;
                    trimArguments = $"{driveLetter}: /O /V";
                }
                else
                {
                    // Fallback: PowerShell Optimize-Volume (available on all modern Windows editions)
                    trimFileName = "powershell.exe";
                    trimArguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"Optimize-Volume -DriveLetter {driveLetter} -ReTrim -Verbose\"";
                }

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = trimFileName,
                        Arguments = trimArguments,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                double progress = 0;

                while (!process.HasExited)
                {
                    _cts.Token.ThrowIfCancellationRequested();
                    progress = Math.Min(98, progress + 5);
                    OptimizeProgress = (int)progress;
                    OptimizeStatusText = $"Executing Windows optimize/TRIM on {driveLetter}:...";
                    await Task.Delay(200, _cts.Token);
                }

                await process.WaitForExitAsync(_cts.Token);
                string error = await process.StandardError.ReadToEndAsync(_cts.Token);
                if (process.ExitCode != 0)
                {
                    throw new Exception(string.IsNullOrWhiteSpace(error) ? "defrag returned a non-zero exit code." : error);
                }

                OptimizeProgress = 100;
                OptimizeStatusText = "TRIM optimization completed successfully.";
                _auditLogService.Append(
                    "INFO",
                    "SSD TOOLBOX",
                    "0x7002",
                    $"TRIM optimization completed. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:.");
                MessageBox.Show(
                    $"TRIM optimization on volume {driveLetter}: completed successfully.",
                    "Optimization Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                try { process?.Kill(); } catch {}
                OptimizeStatusText = "Optimization aborted";
                _auditLogService.Append(
                    "WARNING",
                    "SSD TOOLBOX",
                    "0x7003",
                    $"TRIM optimization cancelled. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:.");
            }
            catch (Exception ex)
            {
                OptimizeStatusText = $"Optimization failed: {ex.Message}";
                _auditLogService.Append(
                    "ERROR",
                    "SSD TOOLBOX",
                    "0x7004",
                    $"TRIM optimization failed. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:, Error={ex.Message}.");
                MessageBox.Show($"TRIM Optimization failed: {ex.Message}", "Optimization Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                process?.Dispose();
                IsOptimizing = false;
                _cts = null;
            }
        }

        private async void ApplyOpConfigurationActual()
        {
            if (_targetSsdDisk == null)
            {
                return;
            }

            // Partition shrink is non-destructive but must not touch the system disk
            if (_targetSsdDisk.IsSystemDisk || new EraseService().IsSystemDisk(_targetSsdDisk))
            {
                MessageBox.Show("Over-Provisioning is blocked on the system disk.", "System Protection Active", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string driveLetter = ResolveFirstDriveLetter(_targetSsdDisk);
            if (string.IsNullOrWhiteSpace(driveLetter))
            {
                MessageBox.Show("Over-Provisioning requires a mounted non-system volume with a drive letter.", "No Target Volume", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            IsOptimizing = true;
            OptimizeProgress = 0;
            OptimizeStatusText = "Calculating partition shrink limits...";
            Process? process = null;

            try
            {
                long totalDiskGb = _targetSsdDisk.SizeBytes / 1024 / 1024 / 1024;
                long shrinkMb = (long)(totalDiskGb * (OpPercent / 100.0) * 1024);

                if (shrinkMb <= 0)
                {
                    throw new Exception("Over-Provisioning size must be greater than zero.");
                }

                string scratchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "partition");
                Directory.CreateDirectory(scratchPath);
                string scriptPath = Path.Combine(scratchPath, "op_shrink.txt");
                string script = $"select volume {driveLetter}\nshrink desired={shrinkMb} minimum={shrinkMb / 2}\n";
                await File.WriteAllTextAsync(scriptPath, script);
                _auditLogService.Append(
                    "WARNING",
                    "SSD TOOLBOX",
                    "0x7101",
                    $"Over-provisioning shrink started. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:, ShrinkMb={shrinkMb}.");

                OptimizeStatusText = $"Executing diskpart shrink on volume {driveLetter}: for {shrinkMb} MB OP...";
                await Task.Delay(500);

                string diskpartPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "diskpart.exe");
                if (!File.Exists(diskpartPath))
                {
                    diskpartPath = "diskpart.exe";
                }

                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = diskpartPath,
                        Arguments = $"/s \"{scriptPath}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();

                for (int i = 0; i <= 95; i += 20)
                {
                    if (process.HasExited)
                    {
                        break;
                    }

                    OptimizeProgress = i;
                    await Task.Delay(300);
                }

                await process.WaitForExitAsync();
                string error = await process.StandardError.ReadToEndAsync();
                if (process.ExitCode != 0)
                {
                    throw new Exception(string.IsNullOrWhiteSpace(error) ? "diskpart shrink returned a non-zero exit code." : error);
                }

                OptimizeProgress = 100;
                OptimizeStatusText = "Over-Provisioning partitioned successfully.";
                _auditLogService.Append(
                    "INFO",
                    "SSD TOOLBOX",
                    "0x7102",
                    $"Over-provisioning shrink completed. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:, ShrinkMb={shrinkMb}.");
                MessageBox.Show(
                    $"Over-Provisioning applied.\n\nTarget capacity: {shrinkMb} MB was removed from volume allocation.",
                    "Over-Provisioning Configured",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                OptimizeStatusText = $"OP Configuration failed: {ex.Message}";
                _auditLogService.Append(
                    "ERROR",
                    "SSD TOOLBOX",
                    "0x7103",
                    $"Over-provisioning shrink failed. Disk={_targetSsdDisk.Index}, Model={_targetSsdDisk.Model}, Volume={driveLetter}:, Error={ex.Message}.");
                MessageBox.Show($"Over-Provisioning setup failed: {ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                process?.Dispose();
                IsOptimizing = false;
            }
        }

        private string ResolveSmartRawValue(string id, string name)
        {
            if (_targetSsdDisk == null)
            {
                return "Unavailable";
            }

            var attribute = _targetSsdDisk.SmartAttributes.FirstOrDefault(a =>
                a.Id.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                a.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

            return attribute?.RawValue ?? "Unavailable";
        }

        private static string ResolveFirstDriveLetter(DiskInfo disk)
        {
            return disk.Partitions
                .Select(p => p.Name)
                .FirstOrDefault(name => name.Contains(":", StringComparison.OrdinalIgnoreCase))?
                .Replace(":", string.Empty, StringComparison.Ordinal)
                .Trim() ?? string.Empty;
        }
    }
}
