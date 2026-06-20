using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Partition.ViewModels
{
    public class PartitionManagerViewModel : ViewModelBase
    {
        private readonly AuditLogService _auditLogService;
        private ObservableCollection<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;
        private PartitionInfo? _selectedPartition;
        
        private bool _isFormatting;
        private int _formatProgress;
        private string _statusText = "Ready";

        // Resize panel state
        private long _resizeShrinkMb;
        private long _resizeExtendMb;
        private long _resizeMaxShrinkMb;
        private long _resizeMaxExtendMb;
        private bool _isResizePanelVisible;

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set { _disks = value; OnPropertyChanged(); }
        }

        public DiskInfo? SelectedDisk
        {
            get => _selectedDisk;
            set
            {
                if (_selectedDisk != value)
                {
                    _selectedDisk = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CurrentPartitions));
                    OnPropertyChanged(nameof(Part1Width));
                    OnPropertyChanged(nameof(Part2Width));
                    OnPropertyChanged(nameof(Part3Width));
                    OnPropertyChanged(nameof(Part4Width));
                    OnPropertyChanged(nameof(UnallocatedWidth));

                    OnPropertyChanged(nameof(Part1Visibility));
                    OnPropertyChanged(nameof(Part2Visibility));
                    OnPropertyChanged(nameof(Part3Visibility));
                    OnPropertyChanged(nameof(Part4Visibility));
                    OnPropertyChanged(nameof(UnallocatedVisibility));

                    if (_selectedDisk != null && _selectedDisk.Partitions.Count > 0)
                    {
                        SelectedPartition = _selectedDisk.Partitions[0];
                    }
                    else
                    {
                        SelectedPartition = null;
                    }
                }
            }
        }

        public List<PartitionInfo> CurrentPartitions => _selectedDisk?.Partitions ?? new List<PartitionInfo>();

        public PartitionInfo? SelectedPartition
        {
            get => _selectedPartition;
            set
            {
                _selectedPartition = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsSystemPartition));
                OnPropertyChanged(nameof(CanFormatPartition));
                OnPropertyChanged(nameof(CanDeletePartition));
                OnPropertyChanged(nameof(ResizeCurrentSizeText));
                OnPropertyChanged(nameof(ResizeFreeText));
                IsResizePanelVisible = false;
                UpdateResizeLimits();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsFormatting
        {
            get => _isFormatting;
            set 
            { 
                _isFormatting = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotFormatting));
                OnPropertyChanged(nameof(CanFormatPartition));
            }
        }

        public bool IsNotFormatting => !IsFormatting;

        public int FormatProgress
        {
            get => _formatProgress;
            set 
            { 
                _formatProgress = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(FormatProgressValue));
                OnPropertyChanged(nameof(FormatRemainingProgress));
            }
        }

        public double FormatProgressValue => FormatProgress;
        public double FormatRemainingProgress => Math.Max(0.01, 100 - FormatProgress);

        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        public bool IsResizePanelVisible
        {
            get => _isResizePanelVisible;
            set { _isResizePanelVisible = value; OnPropertyChanged(); }
        }

        public long ResizeMaxShrinkMb
        {
            get => _resizeMaxShrinkMb;
            private set { _resizeMaxShrinkMb = value; OnPropertyChanged(); }
        }

        public long ResizeMaxExtendMb
        {
            get => _resizeMaxExtendMb;
            private set { _resizeMaxExtendMb = value; OnPropertyChanged(); }
        }

        public long ResizeShrinkMb
        {
            get => _resizeShrinkMb;
            set
            {
                long clamped = Math.Max(0, Math.Min(value, ResizeMaxShrinkMb));
                if (_resizeShrinkMb != clamped)
                {
                    _resizeShrinkMb = clamped;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ResizeShrinkSlider));
                }
            }
        }

        public double ResizeShrinkSlider
        {
            get => ResizeMaxShrinkMb > 0 ? (double)ResizeShrinkMb / ResizeMaxShrinkMb * 100 : 0;
            set => ResizeShrinkMb = (long)(value / 100.0 * ResizeMaxShrinkMb);
        }

        public long ResizeExtendMb
        {
            get => _resizeExtendMb;
            set
            {
                long clamped = Math.Max(0, Math.Min(value, ResizeMaxExtendMb));
                if (_resizeExtendMb != clamped)
                {
                    _resizeExtendMb = clamped;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ResizeExtendSlider));
                }
            }
        }

        public double ResizeExtendSlider
        {
            get => ResizeMaxExtendMb > 0 ? (double)ResizeExtendMb / ResizeMaxExtendMb * 100 : 0;
            set => ResizeExtendMb = (long)(value / 100.0 * ResizeMaxExtendMb);
        }

        public string ResizeCurrentSizeText => SelectedPartition != null
            ? $"현재 크기: {SelectedPartition.SizeBytes / 1024.0 / 1024.0 / 1024.0:F1} GB"
            : string.Empty;

        public string ResizeFreeText => SelectedPartition != null
            ? $"여유 공간: {SelectedPartition.FreeBytes / 1024.0 / 1024.0 / 1024.0:F1} GB"
            : string.Empty;

        public bool IsSystemPartition
        {
            get
            {
                if (SelectedPartition == null) return false;

                // Use WMI-detected flags as primary source (reliable on any boot drive letter)
                if (SelectedPartition.IsSystemVolume || SelectedPartition.IsBootPartition)
                    return true;

                // Secondary: compare against actual system drive root (handles D:, E: boot configs)
                string systemRoot = System.IO.Path.GetPathRoot(
                    Environment.GetFolderPath(Environment.SpecialFolder.System))?.TrimEnd('\\') ?? "C:";
                if (SelectedPartition.Name.Equals(systemRoot, StringComparison.OrdinalIgnoreCase))
                    return true;

                // Tertiary: label heuristics (EFI, WinRE, etc.)
                string label = SelectedPartition.Label.ToUpperInvariant();
                string name  = SelectedPartition.Name.ToUpperInvariant();
                return name.Contains("EFI") ||
                       label.Contains("SYSTEM") ||
                       label.Contains("WINRE") ||
                       label.Contains("RECOVERY") ||
                       label.Contains("WINDOWS") ||
                       label.Contains("OS");
            }
        }

        public bool CanFormatPartition => SelectedPartition != null && !IsSystemPartition && !IsFormatting;
        public bool CanDeletePartition => SelectedPartition != null && !IsSystemPartition && !IsFormatting;
        
        public bool CanConvertDiskStyle
        {
            get
            {
                if (SelectedDisk == null || IsFormatting) return false;
                foreach (var p in SelectedDisk.Partitions)
                {
                    string name = p.Name.ToUpper();
                    string label = p.Label.ToUpper();
                    if (p.IsSystemVolume || p.IsBootPartition || name.Contains("C:") || name.Contains("EFI") || label.Contains("SYSTEM")) return false;
                }
                return true;
            }
        }

        // Partition Map Visual Weight Bindings
        public double Part1Width => GetPartitionWidth(0);
        public double Part2Width => GetPartitionWidth(1);
        public double Part3Width => GetPartitionWidth(2);
        public double Part4Width => GetPartitionWidth(3);
        public double UnallocatedWidth => GetUnallocatedWidth();

        public Visibility Part1Visibility => GetPartitionVisibility(0);
        public Visibility Part2Visibility => GetPartitionVisibility(1);
        public Visibility Part3Visibility => GetPartitionVisibility(2);
        public Visibility Part4Visibility => GetPartitionVisibility(3);
        public Visibility UnallocatedVisibility => UnallocatedWidth > 1 ? Visibility.Visible : Visibility.Collapsed;

        public ICommand FormatPartitionCommand { get; }
        public ICommand DeletePartitionCommand { get; }
        public ICommand ConvertGptMbrCommand { get; }
        public ICommand OpenResizePanelCommand { get; }
        public ICommand ApplyShrinkCommand { get; }
        public ICommand ApplyExtendCommand { get; }
        public ICommand CloseResizePanelCommand { get; }
        public ICommand SelectPartitionCommand { get; }

        public PartitionManagerViewModel()
        {
            _auditLogService = new AuditLogService();
            _ = LoadDisksAsync();
            FormatPartitionCommand = new RelayCommand(o => FormatPartition(), o => CanFormatPartition);
            DeletePartitionCommand = new RelayCommand(o => DeletePartition(), o => CanDeletePartition);
            ConvertGptMbrCommand = new RelayCommand(o => ConvertGptMbr(), o => CanConvertDiskStyle);
            OpenResizePanelCommand = new RelayCommand(o => OpenResizePanel(), o => CanFormatPartition);
            ApplyShrinkCommand = new RelayCommand(o => ApplyShrink(), o => CanFormatPartition && ResizeShrinkMb > 0 && !IsFormatting);
            ApplyExtendCommand = new RelayCommand(o => ApplyExtend(), o => CanFormatPartition && ResizeExtendMb > 0 && ResizeMaxExtendMb > 0 && !IsFormatting);
            CloseResizePanelCommand = new RelayCommand(o => { IsResizePanelVisible = false; });
            SelectPartitionCommand = new RelayCommand(o =>
            {
                if (o is PartitionInfo p) SelectedPartition = p;
            });
        }

        private async Task LoadDisksAsync()
        {
            var diskList = await DiskCache.Instance.GetDisksAsync();
            Disks = new ObservableCollection<DiskInfo>(diskList);
            if (Disks.Count > 0)
            {
                SelectedDisk = Disks[0];
            }
        }

        private async Task RefreshDisksAsync()
        {
            var diskList = await DiskCache.Instance.RefreshAsync();
            Disks = new ObservableCollection<DiskInfo>(diskList);
            if (Disks.Count > 0)
            {
                SelectedDisk = Disks[0];
            }
            OnPropertyChanged(nameof(CurrentPartitions));
        }

        private double GetPartitionWidth(int index)
        {
            if (SelectedDisk == null || SelectedDisk.Partitions.Count <= index) return 0.01;
            double pct = ((double)SelectedDisk.Partitions[index].SizeBytes / SelectedDisk.SizeBytes) * 100;
            return Math.Max(1.0, pct);
        }

        private Visibility GetPartitionVisibility(int index)
        {
            return (SelectedDisk != null && SelectedDisk.Partitions.Count > index) ? Visibility.Visible : Visibility.Collapsed;
        }

        private double GetUnallocatedWidth()
        {
            if (SelectedDisk == null) return 0.01;
            long totalAllocated = 0;
            foreach (var p in SelectedDisk.Partitions)
            {
                totalAllocated += p.SizeBytes;
            }
            long diff = SelectedDisk.SizeBytes - totalAllocated;
            if (diff <= 1024 * 1024 * 1024) return 0.01; // Less than 1GB difference is ignored as partition overhead
            double pct = ((double)diff / SelectedDisk.SizeBytes) * 100;
            return Math.Max(0.01, pct);
        }

        private async Task<(bool Success, string Output)> RunDiskpartCommandAsync(string scriptContent)
        {
            string scratchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "partition");
            try
            {
                if (!Directory.Exists(scratchPath))
                {
                    Directory.CreateDirectory(scratchPath);
                }

                string scriptPath = Path.Combine(scratchPath, "part_script.txt");
                await File.WriteAllTextAsync(scriptPath, scriptContent);

                string diskpartPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "diskpart.exe");
                if (!File.Exists(diskpartPath)) diskpartPath = "diskpart.exe";

                var output = new System.Text.StringBuilder();
                var process = new Process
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

                process.OutputDataReceived += (s, e) => { if (e.Data != null) output.AppendLine(e.Data); };
                process.ErrorDataReceived  += (s, e) => { if (e.Data != null) output.AppendLine(e.Data); };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                await process.WaitForExitAsync();

                string outStr = output.ToString();
                bool exitOk = process.ExitCode == 0;
                bool successConfirmed = outStr.Contains("DiskPart succeeded", StringComparison.OrdinalIgnoreCase) ||
                                        outStr.Contains("successfully", StringComparison.OrdinalIgnoreCase);

                return (exitOk && successConfirmed, outStr);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        private async void FormatPartition()
        {
            if (SelectedPartition == null || IsSystemPartition) return;

            string driveLetter = SelectedPartition.Name.Replace(":", "").Trim();
            if (string.IsNullOrEmpty(driveLetter) || driveLetter.Length != 1)
            {
                StatusText = "Format blocked: partition has no drive letter (EFI/Recovery volumes cannot be formatted here).";
                return;
            }

            IsFormatting = true;
            FormatProgress = 0;
            StatusText = $"Formatting Volume {SelectedPartition.Name} ({SelectedPartition.FileSystem}) via diskpart...";

            try
            {
                string fsType = SelectedPartition.FileSystem.ToLower().Contains("fat32") ? "fat32" : "ntfs";
                string script = $"select volume {driveLetter}\nformat fs={fsType} quick label=\"{SelectedPartition.Label}\"\n";
                _auditLogService.Append(
                    "WARNING",
                    "PARTITION",
                    "0x4001",
                    $"Format started. Volume={SelectedPartition.Name}, Label={SelectedPartition.Label}, FileSystem={fsType}.");

                var formatTask = RunDiskpartCommandAsync(script);
                for (int i = 0; i <= 90; i += 15)
                {
                    if (formatTask.IsCompleted) break;
                    FormatProgress = i;
                    await Task.Delay(250);
                }

                var (success, formatOutput) = await formatTask;
                if (success)
                {
                    FormatProgress = 100;
                    StatusText = $"Volume {SelectedPartition.Name} Formatted Successfully.";
                    _auditLogService.Append(
                        "INFO",
                        "PARTITION",
                        "0x4002",
                        $"Format completed. Volume={SelectedPartition.Name}, Label={SelectedPartition.Label}, FileSystem={fsType}.");
                    await RefreshDisksAsync();
                }
                else
                {
                    throw new Exception($"diskpart format failed. Output:\n{formatOutput}");
                }
            }
            catch (Exception ex)
            {
                StatusText = $"Format Error: {ex.Message}";
                _auditLogService.Append(
                    "ERROR",
                    "PARTITION",
                    "0x4003",
                    $"Format failed. Volume={SelectedPartition.Name}, Error={ex.Message}.");
            }
            finally
            {
                IsFormatting = false;
            }
        }

        private async void DeletePartition()
        {
            if (SelectedPartition == null || IsSystemPartition) return;

            var result = MessageBox.Show($"Warning: All data on volume {SelectedPartition.Name} ({SelectedPartition.Label}) will be permanently deleted. Do you want to proceed?",
                "Confirm Volume Deletion", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                string driveLetter = SelectedPartition.Name.Replace(":", "").Trim();
                if (string.IsNullOrEmpty(driveLetter) || driveLetter.Length != 1)
                {
                    StatusText = "Delete blocked: partition has no drive letter (EFI/Recovery volumes cannot be deleted here).";
                    return;
                }

                IsFormatting = true;
                FormatProgress = 0;
                StatusText = $"Deleting partition volume {SelectedPartition.Name} via diskpart...";

                try
                {
                    string script = $"select volume {driveLetter}\ndelete volume\n";
                    _auditLogService.Append(
                        "WARNING",
                        "PARTITION",
                        "0x4101",
                        $"Delete volume started. Volume={SelectedPartition.Name}, Label={SelectedPartition.Label}.");

                    var deleteTask = RunDiskpartCommandAsync(script);
                    for (int i = 0; i <= 90; i += 20)
                    {
                        if (deleteTask.IsCompleted) break;
                        FormatProgress = i;
                        await Task.Delay(200);
                    }

                    var (success, deleteOutput) = await deleteTask;
                    if (success)
                    {
                        FormatProgress = 100;
                        StatusText = $"Volume {SelectedPartition.Name} deleted successfully.";
                        _auditLogService.Append(
                            "INFO",
                            "PARTITION",
                            "0x4102",
                            $"Delete volume completed. Volume={SelectedPartition.Name}, Label={SelectedPartition.Label}.");
                        MessageBox.Show($"Partition volume {SelectedPartition.Name} has been successfully deleted.", "Volume Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                        await RefreshDisksAsync();
                    }
                    else
                    {
                        throw new Exception($"diskpart delete volume failed. Output:\n{deleteOutput}");
                    }
                }
                catch (Exception ex)
                {
                    StatusText = $"Deletion Error: {ex.Message}";
                    _auditLogService.Append(
                        "ERROR",
                        "PARTITION",
                        "0x4103",
                        $"Delete volume failed. Volume={SelectedPartition.Name}, Error={ex.Message}.");
                }
                finally
                {
                    IsFormatting = false;
                }
            }
        }

        private void UpdateResizeLimits()
        {
            if (SelectedPartition == null)
            {
                ResizeMaxShrinkMb = 0;
                ResizeMaxExtendMb = 0;
                ResizeShrinkMb = 0;
                ResizeExtendMb = 0;
                return;
            }

            // Max shrink = free space on the partition minus 512 MB safety margin
            long freeWithMargin = SelectedPartition.FreeBytes - (512L * 1024 * 1024);
            ResizeMaxShrinkMb = Math.Max(0, freeWithMargin / 1024 / 1024);

            // Max extend = unallocated space on the disk
            long totalAllocated = 0;
            if (SelectedDisk != null)
            {
                foreach (var p in SelectedDisk.Partitions)
                    totalAllocated += p.SizeBytes;
                long unallocated = SelectedDisk.SizeBytes - totalAllocated;
                ResizeMaxExtendMb = Math.Max(0, unallocated / 1024 / 1024);
            }
            else
            {
                ResizeMaxExtendMb = 0;
            }

            ResizeShrinkMb = 0;
            ResizeExtendMb = 0;
        }

        private void OpenResizePanel()
        {
            UpdateResizeLimits();
            IsResizePanelVisible = true;
        }

        private async void ApplyShrink()
        {
            if (SelectedPartition == null || ResizeShrinkMb <= 0) return;

            string driveLetter = SelectedPartition.Name.Replace(":", "").Trim();
            if (string.IsNullOrEmpty(driveLetter) || driveLetter.Length != 1)
            {
                StatusText = "Shrink blocked: partition has no drive letter (EFI/Recovery volumes cannot be resized).";
                return;
            }

            var confirm = MessageBox.Show(
                $"Shrink volume {SelectedPartition.Name} by {ResizeShrinkMb:N0} MB?\n\nThis will reduce the partition by reclaiming unneeded free space. No data will be lost.",
                "Confirm Shrink", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            IsFormatting = true;
            FormatProgress = 0;
            StatusText = $"Shrinking volume {SelectedPartition.Name} by {ResizeShrinkMb:N0} MB...";

            try
            {
                _auditLogService.Append("WARNING", "PARTITION", "0x4301",
                    $"Shrink started. Volume={SelectedPartition.Name}, ShrinkMb={ResizeShrinkMb}.");

                string script = $"select volume {driveLetter}\nshrink desired={ResizeShrinkMb} minimum={ResizeShrinkMb}\n";
                var shrinkTask = RunDiskpartCommandAsync(script);

                for (int i = 0; i <= 90; i += 15)
                {
                    if (shrinkTask.IsCompleted) break;
                    FormatProgress = i;
                    await Task.Delay(300);
                }

                var (success, output) = await shrinkTask;
                if (success)
                {
                    FormatProgress = 100;
                    StatusText = $"Volume {SelectedPartition.Name} successfully shrunk by {ResizeShrinkMb:N0} MB.";
                    _auditLogService.Append("INFO", "PARTITION", "0x4302",
                        $"Shrink completed. Volume={SelectedPartition.Name}, ShrinkMb={ResizeShrinkMb}.");
                    IsResizePanelVisible = false;
                    await RefreshDisksAsync();
                }
                else
                {
                    throw new Exception($"diskpart shrink failed:\n{output}");
                }
            }
            catch (Exception ex)
            {
                StatusText = $"Shrink Error: {ex.Message}";
                _auditLogService.Append("ERROR", "PARTITION", "0x4303",
                    $"Shrink failed. Volume={SelectedPartition.Name}, Error={ex.Message}.");
            }
            finally
            {
                IsFormatting = false;
            }
        }

        private async void ApplyExtend()
        {
            if (SelectedPartition == null || ResizeExtendMb <= 0) return;

            string driveLetter = SelectedPartition.Name.Replace(":", "").Trim();
            if (string.IsNullOrEmpty(driveLetter) || driveLetter.Length != 1)
            {
                StatusText = "Extend blocked: partition has no drive letter.";
                return;
            }

            var confirm = MessageBox.Show(
                $"Extend volume {SelectedPartition.Name} by {ResizeExtendMb:N0} MB?\n\nThis will use unallocated space on the disk.",
                "Confirm Extend", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            IsFormatting = true;
            FormatProgress = 0;
            StatusText = $"Extending volume {SelectedPartition.Name} by {ResizeExtendMb:N0} MB...";

            try
            {
                _auditLogService.Append("WARNING", "PARTITION", "0x4401",
                    $"Extend started. Volume={SelectedPartition.Name}, ExtendMb={ResizeExtendMb}.");

                string script = $"select volume {driveLetter}\nextend size={ResizeExtendMb}\n";
                var extendTask = RunDiskpartCommandAsync(script);

                for (int i = 0; i <= 90; i += 15)
                {
                    if (extendTask.IsCompleted) break;
                    FormatProgress = i;
                    await Task.Delay(300);
                }

                var (success, output) = await extendTask;
                if (success)
                {
                    FormatProgress = 100;
                    StatusText = $"Volume {SelectedPartition.Name} successfully extended by {ResizeExtendMb:N0} MB.";
                    _auditLogService.Append("INFO", "PARTITION", "0x4402",
                        $"Extend completed. Volume={SelectedPartition.Name}, ExtendMb={ResizeExtendMb}.");
                    IsResizePanelVisible = false;
                    await RefreshDisksAsync();
                }
                else
                {
                    throw new Exception($"diskpart extend failed:\n{output}");
                }
            }
            catch (Exception ex)
            {
                StatusText = $"Extend Error: {ex.Message}";
                _auditLogService.Append("ERROR", "PARTITION", "0x4403",
                    $"Extend failed. Volume={SelectedPartition.Name}, Error={ex.Message}.");
            }
            finally
            {
                IsFormatting = false;
            }
        }

        private async void ConvertGptMbr()
        {
            if (SelectedDisk == null || !CanConvertDiskStyle) return;

            var eraseService = new EraseService();
            try
            {
                eraseService.ValidateDestructiveTarget(SelectedDisk);
            }
            catch (Exception ex)
            {
                StatusText = $"Conversion blocked: {ex.Message}";
                return;
            }

            string currentStyle = SelectedDisk.Type == "NVMe" ? "GPT" : "MBR";
            string targetStyle = currentStyle == "GPT" ? "MBR" : "GPT";

            var result = MessageBox.Show($"DANGEROUS DESTRUCTIVE WRITE: Converting partition style to {targetStyle} will COMPLETELY CLEAN THE ENTIRE DISK {SelectedDisk.Index}!\nAre you absolutely sure you want to clean all volumes and convert?",
                "Destructive Convert Partition Table Style", MessageBoxButton.YesNo, MessageBoxImage.Error);

            if (result == MessageBoxResult.Yes)
            {
                IsFormatting = true;
                FormatProgress = 0;
                StatusText = $"Initializing disk {SelectedDisk.Index} and converting to {targetStyle} format...";

                try
                {
                    string script = $"select disk {SelectedDisk.Index}\nclean\nconvert {targetStyle.ToLower()}\n";
                    _auditLogService.Append(
                        "WARNING",
                        "PARTITION",
                        "0x4201",
                        $"Disk style conversion started. Disk={SelectedDisk.Index}, TargetStyle={targetStyle}.");

                    var convertTask = RunDiskpartCommandAsync(script);
                    for (int i = 0; i <= 90; i += 10)
                    {
                        if (convertTask.IsCompleted) break;
                        FormatProgress = i;
                        await Task.Delay(300);
                    }

                    var (success, convertOutput) = await convertTask;
                    if (success)
                    {
                        FormatProgress = 100;
                        StatusText = $"Disk {SelectedDisk.Index} successfully converted to {targetStyle}.";
                        _auditLogService.Append(
                            "INFO",
                            "PARTITION",
                            "0x4202",
                            $"Disk style conversion completed. Disk={SelectedDisk.Index}, TargetStyle={targetStyle}.");
                        MessageBox.Show($"Disk partition table format successfully converted to {targetStyle}.", "Conversion Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                        await RefreshDisksAsync();
                    }
                    else
                    {
                        throw new Exception($"diskpart convert failed. Output:\n{convertOutput}");
                    }
                }
                catch (Exception ex)
                {
                    StatusText = $"Conversion Error: {ex.Message}";
                    _auditLogService.Append(
                        "ERROR",
                        "PARTITION",
                        "0x4203",
                        $"Disk style conversion failed. Disk={SelectedDisk.Index}, TargetStyle={targetStyle}, Error={ex.Message}.");
                }
                finally
                {
                    IsFormatting = false;
                }
            }
        }
    }
}
