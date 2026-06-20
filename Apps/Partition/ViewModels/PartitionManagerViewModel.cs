using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Partition.ViewModels
{
    // One proportional block in the disk visual map
    public class PartitionBlock : ViewModelBase
    {
        public PartitionInfo Partition { get; init; } = null!;
        public string DriveLetter { get; init; } = string.Empty;
        public string Caption { get; init; } = string.Empty;
        public string SizeText { get; init; } = string.Empty;
        public string ToolTipText { get; init; } = string.Empty;
        public double BlockPixelWidth { get; init; }
        public Thickness BlockMargin { get; init; }
        public Brush BlockBackground { get; init; } = Brushes.Transparent;
        public Brush BlockBorderBrush { get; init; } = Brushes.Gray;
        public Brush LabelColor { get; init; } = Brushes.White;
    }

    // Per-disk row in the visual map + partition table
    public class DiskViewModel : ViewModelBase
    {
        public DiskInfo Disk { get; init; } = null!;
        public string IndexLabel => $"디스크 {Disk.Index + 1}";
        public string Model => Disk.Model;
        public string Type => Disk.Type;
        public string SizeTextShort
        {
            get
            {
                double gb = Disk.SizeBytes / (1024.0 * 1024 * 1024);
                return gb >= 1024 ? $"{gb / 1024:F2} TB" : $"{gb:F0} GB";
            }
        }
        public List<PartitionInfo> Partitions => Disk.Partitions;
        public ObservableCollection<PartitionBlock> PartitionBlocks { get; init; } = new();
    }

    public class PartitionManagerViewModel : ViewModelBase
    {
        private readonly AuditLogService _auditLogService;
        private ObservableCollection<DiskViewModel> _disks = new();
        private PartitionInfo? _selectedPartition;

        private bool _isFormatting;
        private int _formatProgress;
        private string _statusText = "준비됨";

        private long _resizeShrinkMb;
        private long _resizeExtendMb;
        private long _resizeMaxShrinkMb;
        private long _resizeMaxExtendMb;
        private bool _isResizePanelVisible;

        // map panel width for proportion calculation
        private const double MapPanelWidth = 900.0;

        public ObservableCollection<DiskViewModel> Disks
        {
            get => _disks;
            set { _disks = value; OnPropertyChanged(); OnPropertyChanged(nameof(DiskCountText)); }
        }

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
                OnPropertyChanged(nameof(HasSelectedPartition));
                OnPropertyChanged(nameof(ResizeCurrentSizeText));
                OnPropertyChanged(nameof(ResizeFreeText));
                IsResizePanelVisible = false;
                UpdateResizeLimits();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool HasSelectedPartition => _selectedPartition != null;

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

        public string DiskCountText => $"디스크 {Disks.Count}개";

        public bool IsResizePanelVisible
        {
            get => _isResizePanelVisible;
            set { _isResizePanelVisible = value; OnPropertyChanged(); }
        }

        public long ResizeMaxShrinkMb { get => _resizeMaxShrinkMb; private set { _resizeMaxShrinkMb = value; OnPropertyChanged(); } }
        public long ResizeMaxExtendMb { get => _resizeMaxExtendMb; private set { _resizeMaxExtendMb = value; OnPropertyChanged(); } }

        public long ResizeShrinkMb
        {
            get => _resizeShrinkMb;
            set
            {
                long c = Math.Max(0, Math.Min(value, ResizeMaxShrinkMb));
                if (_resizeShrinkMb != c) { _resizeShrinkMb = c; OnPropertyChanged(); OnPropertyChanged(nameof(ResizeShrinkSlider)); }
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
                long c = Math.Max(0, Math.Min(value, ResizeMaxExtendMb));
                if (_resizeExtendMb != c) { _resizeExtendMb = c; OnPropertyChanged(); OnPropertyChanged(nameof(ResizeExtendSlider)); }
            }
        }

        public double ResizeExtendSlider
        {
            get => ResizeMaxExtendMb > 0 ? (double)ResizeExtendMb / ResizeMaxExtendMb * 100 : 0;
            set => ResizeExtendMb = (long)(value / 100.0 * ResizeMaxExtendMb);
        }

        public string ResizeCurrentSizeText => SelectedPartition != null
            ? $"현재: {SelectedPartition.SizeBytesText}" : string.Empty;

        public string ResizeFreeText => SelectedPartition != null
            ? $"여유: {SelectedPartition.FreeBytesText}" : string.Empty;

        public bool IsSystemPartition
        {
            get
            {
                if (SelectedPartition == null) return false;
                if (SelectedPartition.IsSystemVolume || SelectedPartition.IsBootPartition) return true;
                string systemRoot = Path.GetPathRoot(
                    Environment.GetFolderPath(Environment.SpecialFolder.System))?.TrimEnd('\\') ?? "C:";
                if (SelectedPartition.Name.Equals(systemRoot, StringComparison.OrdinalIgnoreCase)) return true;
                string label = SelectedPartition.Label.ToUpperInvariant();
                string name = SelectedPartition.Name.ToUpperInvariant();
                return name.Contains("EFI") || label.Contains("SYSTEM") || label.Contains("WINRE") ||
                       label.Contains("RECOVERY") || label.Contains("WINDOWS") || label.Contains("OS");
            }
        }

        public bool CanFormatPartition => SelectedPartition != null && !IsSystemPartition && !IsFormatting;
        public bool CanDeletePartition => SelectedPartition != null && !IsSystemPartition && !IsFormatting;

        public bool CanConvertDiskStyle
        {
            get
            {
                if (IsFormatting) return false;
                // Find the disk that owns the selected partition
                foreach (var dvm in Disks)
                {
                    foreach (var p in dvm.Disk.Partitions)
                    {
                        if (p.IsSystemVolume || p.IsBootPartition) return false;
                        string name = p.Name.ToUpper();
                        string label = p.Label.ToUpper();
                        if (name.Contains("C:") || name.Contains("EFI") || label.Contains("SYSTEM")) return false;
                    }
                }
                return Disks.Count > 0;
            }
        }

        public ICommand FormatPartitionCommand { get; }
        public ICommand DeletePartitionCommand { get; }
        public ICommand ConvertGptMbrCommand { get; }
        public ICommand OpenResizePanelCommand { get; }
        public ICommand ApplyShrinkCommand { get; }
        public ICommand ApplyExtendCommand { get; }
        public ICommand CloseResizePanelCommand { get; }
        public ICommand SelectPartitionCommand { get; }
        public ICommand RefreshCommand { get; }

        public PartitionManagerViewModel()
        {
            _auditLogService = new AuditLogService();
            _ = LoadDisksAsync();

            FormatPartitionCommand  = new RelayCommand(_ => FormatPartition(),  _ => CanFormatPartition);
            DeletePartitionCommand  = new RelayCommand(_ => DeletePartition(),  _ => CanDeletePartition);
            ConvertGptMbrCommand    = new RelayCommand(_ => ConvertGptMbr(),   _ => CanConvertDiskStyle);
            OpenResizePanelCommand  = new RelayCommand(_ => OpenResizePanel(), _ => CanFormatPartition);
            ApplyShrinkCommand      = new RelayCommand(_ => ApplyShrink(),     _ => CanFormatPartition && ResizeShrinkMb > 0 && !IsFormatting);
            ApplyExtendCommand      = new RelayCommand(_ => ApplyExtend(),     _ => CanFormatPartition && ResizeExtendMb > 0 && ResizeMaxExtendMb > 0 && !IsFormatting);
            CloseResizePanelCommand = new RelayCommand(_ => { IsResizePanelVisible = false; });
            SelectPartitionCommand  = new RelayCommand(o => { if (o is PartitionInfo p) SelectedPartition = p; });
            RefreshCommand          = new RelayCommand(async _ => await RefreshDisksAsync());
        }

        private async Task LoadDisksAsync()
        {
            StatusText = "디스크 정보 로딩 중...";
            var diskList = await DiskCache.Instance.GetDisksAsync();
            BuildDiskViewModels(diskList);
            StatusText = $"디스크 {Disks.Count}개 로드 완료";
        }

        private async Task RefreshDisksAsync()
        {
            StatusText = "새로 고침 중...";
            IsResizePanelVisible = false;
            var diskList = await DiskCache.Instance.RefreshAsync();
            BuildDiskViewModels(diskList);
            StatusText = $"새로 고침 완료 — 디스크 {Disks.Count}개";
        }

        private void BuildDiskViewModels(IList<DiskInfo> diskList)
        {
            var dvms = new ObservableCollection<DiskViewModel>();
            foreach (var disk in diskList)
            {
                var dvm = new DiskViewModel { Disk = disk };
                BuildPartitionBlocks(dvm);
                dvms.Add(dvm);
            }
            Disks = dvms;
        }

        private static void BuildPartitionBlocks(DiskViewModel dvm)
        {
            dvm.PartitionBlocks.Clear();
            var disk = dvm.Disk;
            if (disk.SizeBytes <= 0 || disk.Partitions.Count == 0)
            {
                // show single "Unallocated" block
                dvm.PartitionBlocks.Add(new PartitionBlock
                {
                    Partition = new PartitionInfo { Name = "*", Label = "할당되지 않음", SizeBytes = disk.SizeBytes },
                    DriveLetter = "*",
                    Caption = "할당되지 않음",
                    SizeText = FormatBytes(disk.SizeBytes),
                    ToolTipText = "할당되지 않음",
                    BlockPixelWidth = MapPanelWidth - 2,
                    BlockMargin = new Thickness(1, 4, 1, 4),
                    BlockBackground = new SolidColorBrush(Color.FromArgb(0x18, 0xFF, 0xB3, 0x00)),
                    BlockBorderBrush = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xB3, 0x00)),
                    LabelColor = new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x00)),
                });
                return;
            }

            double left = 1.0;
            for (int i = 0; i < disk.Partitions.Count; i++)
            {
                var p = disk.Partitions[i];
                double ratio = disk.SizeBytes > 0 ? (double)p.SizeBytes / disk.SizeBytes : 0;
                double pixW = Math.Max(50, ratio * MapPanelWidth);
                bool isLast = (i == disk.Partitions.Count - 1);

                Brush bg, border, label;
                if (p.IsBootPartition && p.FileSystem.Equals("FAT32", StringComparison.OrdinalIgnoreCase))
                {
                    // EFI — green
                    bg = new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0xC8, 0x53));
                    border = new SolidColorBrush(Color.FromArgb(0x80, 0x00, 0xC8, 0x53));
                    label = new SolidColorBrush(Color.FromRgb(0x00, 0xC8, 0x53));
                }
                else if (p.IsSystemVolume || p.IsBootPartition)
                {
                    // System/Boot — red
                    bg = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0x52, 0x52));
                    border = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0x52, 0x52));
                    label = new SolidColorBrush(Color.FromRgb(0xFF, 0x52, 0x52));
                }
                else
                {
                    // Data — accent blue
                    bg = new SolidColorBrush(Color.FromArgb(0x18, 0x00, 0xD9, 0xFF));
                    border = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0xD9, 0xFF));
                    label = new SolidColorBrush(Color.FromRgb(0xF0, 0xF5, 0xFA));
                }

                string letter = string.IsNullOrEmpty(p.Name) || p.Name == "*" ? p.FileSystem : p.Name;
                string caption = string.IsNullOrEmpty(p.Label) ? p.FileSystem : p.Label;

                dvm.PartitionBlocks.Add(new PartitionBlock
                {
                    Partition = p,
                    DriveLetter = letter,
                    Caption = caption,
                    SizeText = p.SizeBytesText,
                    ToolTipText = $"{letter} | {p.Label} | {p.FileSystem} | {p.SizeBytesText}",
                    BlockPixelWidth = pixW - (isLast ? 2 : 3),
                    BlockMargin = new Thickness(left, 4, 0, 4),
                    BlockBackground = bg,
                    BlockBorderBrush = border,
                    LabelColor = label,
                });
                left += pixW;
            }

            // Unallocated remainder
            long allocated = 0;
            foreach (var p in disk.Partitions) allocated += p.SizeBytes;
            long unalloc = disk.SizeBytes - allocated;
            if (unalloc > 512L * 1024 * 1024)
            {
                double ratio = (double)unalloc / disk.SizeBytes;
                double pixW = Math.Max(30, ratio * MapPanelWidth);
                dvm.PartitionBlocks.Add(new PartitionBlock
                {
                    Partition = new PartitionInfo { Name = "*", Label = "할당되지 않음", SizeBytes = unalloc },
                    DriveLetter = "*",
                    Caption = "할당되지 않음",
                    SizeText = FormatBytes(unalloc),
                    ToolTipText = $"할당되지 않음 | {FormatBytes(unalloc)}",
                    BlockPixelWidth = pixW - 2,
                    BlockMargin = new Thickness(left, 4, 1, 4),
                    BlockBackground = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xB3, 0x00)),
                    BlockBorderBrush = new SolidColorBrush(Color.FromArgb(0x44, 0xFF, 0xB3, 0x00)),
                    LabelColor = new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x00)),
                });
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024 * 1024):F2} TB";
            if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
            return $"{bytes / (1024.0 * 1024):F0} MB";
        }

        // ── Find disk that owns SelectedPartition ──
        private DiskInfo? OwnerDisk
        {
            get
            {
                if (SelectedPartition == null) return null;
                foreach (var dvm in Disks)
                    if (dvm.Disk.Partitions.Contains(SelectedPartition)) return dvm.Disk;
                return null;
            }
        }

        private void UpdateResizeLimits()
        {
            if (SelectedPartition == null) { ResizeMaxShrinkMb = ResizeMaxExtendMb = ResizeShrinkMb = ResizeExtendMb = 0; return; }
            long freeWithMargin = SelectedPartition.FreeBytes - (512L * 1024 * 1024);
            ResizeMaxShrinkMb = Math.Max(0, freeWithMargin / 1024 / 1024);
            var disk = OwnerDisk;
            if (disk != null)
            {
                long tot = 0; foreach (var p in disk.Partitions) tot += p.SizeBytes;
                ResizeMaxExtendMb = Math.Max(0, (disk.SizeBytes - tot) / 1024 / 1024);
            }
            else ResizeMaxExtendMb = 0;
            ResizeShrinkMb = 0; ResizeExtendMb = 0;
        }

        private void OpenResizePanel() { UpdateResizeLimits(); IsResizePanelVisible = true; }

        // ── diskpart helpers ──
        private async Task<(bool Success, string Output)> RunDiskpartAsync(string script)
        {
            string scratchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "partition");
            try
            {
                Directory.CreateDirectory(scratchPath);
                string scriptPath = Path.Combine(scratchPath, "part_script.txt");
                await File.WriteAllTextAsync(scriptPath, script);
                string diskpartExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "diskpart.exe");
                if (!File.Exists(diskpartExe)) diskpartExe = "diskpart.exe";
                var sb = new System.Text.StringBuilder();
                var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = diskpartExe, Arguments = $"/s \"{scriptPath}\"",
                        RedirectStandardOutput = true, RedirectStandardError = true,
                        UseShellExecute = false, CreateNoWindow = true
                    }
                };
                proc.OutputDataReceived += (s, e) => { if (e.Data != null) sb.AppendLine(e.Data); };
                proc.ErrorDataReceived  += (s, e) => { if (e.Data != null) sb.AppendLine(e.Data); };
                proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
                await proc.WaitForExitAsync();
                string out_ = sb.ToString();
                bool ok = proc.ExitCode == 0 &&
                    (out_.Contains("succeeded", StringComparison.OrdinalIgnoreCase) ||
                     out_.Contains("successfully", StringComparison.OrdinalIgnoreCase));
                return (ok, out_);
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        private string? GetDriveLetter()
        {
            if (SelectedPartition == null) return null;
            string dl = SelectedPartition.Name.Replace(":", "").Trim();
            return (string.IsNullOrEmpty(dl) || dl.Length != 1) ? null : dl;
        }

        // ── Operations ──
        private async void FormatPartition()
        {
            if (SelectedPartition == null || IsSystemPartition) return;
            string? dl = GetDriveLetter();
            if (dl == null) { StatusText = "포맷 차단: 드라이브 문자 없음 (EFI/복구 볼륨)."; return; }
            IsFormatting = true; FormatProgress = 0;
            StatusText = $"볼륨 {SelectedPartition.Name} 포맷 중 (diskpart)...";
            try
            {
                string fs = SelectedPartition.FileSystem.ToLower().Contains("fat32") ? "fat32" : "ntfs";
                string script = $"select volume {dl}\nformat fs={fs} quick label=\"{SelectedPartition.Label}\"\n";
                _auditLogService.Append("WARNING", "PARTITION", "0x4001",
                    $"Format started. Volume={SelectedPartition.Name}, FS={fs}.");
                var task = RunDiskpartAsync(script);
                for (int i = 0; i <= 90 && !task.IsCompleted; i += 15) { FormatProgress = i; await Task.Delay(250); }
                var (ok, output) = await task;
                FormatProgress = 100;
                if (ok)
                {
                    StatusText = $"볼륨 {SelectedPartition.Name} 포맷 완료.";
                    _auditLogService.Append("INFO", "PARTITION", "0x4002", $"Format done. Volume={SelectedPartition.Name}.");
                    await RefreshDisksAsync();
                }
                else throw new Exception(output);
            }
            catch (Exception ex)
            {
                StatusText = $"포맷 오류: {ex.Message}";
                _auditLogService.Append("ERROR", "PARTITION", "0x4003", $"Format failed. Error={ex.Message}.");
            }
            finally { IsFormatting = false; }
        }

        private async void DeletePartition()
        {
            if (SelectedPartition == null || IsSystemPartition) return;
            var res = MessageBox.Show(
                $"볼륨 {SelectedPartition.Name} ({SelectedPartition.Label})의 모든 데이터가 영구 삭제됩니다. 계속하시겠습니까?",
                "볼륨 삭제 확인", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
            string? dl = GetDriveLetter();
            if (dl == null) { StatusText = "삭제 차단: 드라이브 문자 없음."; return; }
            IsFormatting = true; FormatProgress = 0;
            StatusText = $"볼륨 {SelectedPartition.Name} 삭제 중...";
            try
            {
                string script = $"select volume {dl}\ndelete volume\n";
                _auditLogService.Append("WARNING", "PARTITION", "0x4101", $"Delete started. Volume={SelectedPartition.Name}.");
                var task = RunDiskpartAsync(script);
                for (int i = 0; i <= 90 && !task.IsCompleted; i += 20) { FormatProgress = i; await Task.Delay(200); }
                var (ok, output) = await task;
                FormatProgress = 100;
                if (ok)
                {
                    StatusText = $"볼륨 {SelectedPartition.Name} 삭제 완료.";
                    _auditLogService.Append("INFO", "PARTITION", "0x4102", $"Delete done. Volume={SelectedPartition.Name}.");
                    MessageBox.Show($"볼륨 {SelectedPartition.Name}이 삭제되었습니다.", "삭제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    await RefreshDisksAsync();
                }
                else throw new Exception(output);
            }
            catch (Exception ex)
            {
                StatusText = $"삭제 오류: {ex.Message}";
                _auditLogService.Append("ERROR", "PARTITION", "0x4103", $"Delete failed. Error={ex.Message}.");
            }
            finally { IsFormatting = false; }
        }

        private async void ApplyShrink()
        {
            if (SelectedPartition == null || ResizeShrinkMb <= 0) return;
            string? dl = GetDriveLetter();
            if (dl == null) { StatusText = "축소 차단: 드라이브 문자 없음."; return; }
            var confirm = MessageBox.Show(
                $"볼륨 {SelectedPartition.Name}을 {ResizeShrinkMb:N0} MB 축소합니까? 데이터는 손실되지 않습니다.",
                "축소 확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
            IsFormatting = true; FormatProgress = 0;
            StatusText = $"볼륨 {SelectedPartition.Name} 축소 중 ({ResizeShrinkMb:N0} MB)...";
            try
            {
                string script = $"select volume {dl}\nshrink desired={ResizeShrinkMb} minimum={ResizeShrinkMb}\n";
                _auditLogService.Append("WARNING", "PARTITION", "0x4301", $"Shrink started. Volume={SelectedPartition.Name}, MB={ResizeShrinkMb}.");
                var task = RunDiskpartAsync(script);
                for (int i = 0; i <= 90 && !task.IsCompleted; i += 15) { FormatProgress = i; await Task.Delay(300); }
                var (ok, output) = await task;
                FormatProgress = 100;
                if (ok) { StatusText = $"볼륨 {SelectedPartition.Name} 축소 완료."; IsResizePanelVisible = false; await RefreshDisksAsync(); }
                else throw new Exception(output);
            }
            catch (Exception ex) { StatusText = $"축소 오류: {ex.Message}"; }
            finally { IsFormatting = false; }
        }

        private async void ApplyExtend()
        {
            if (SelectedPartition == null || ResizeExtendMb <= 0) return;
            string? dl = GetDriveLetter();
            if (dl == null) { StatusText = "확장 차단: 드라이브 문자 없음."; return; }
            var confirm = MessageBox.Show(
                $"볼륨 {SelectedPartition.Name}을 {ResizeExtendMb:N0} MB 확장합니까? 미할당 공간이 사용됩니다.",
                "확장 확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
            IsFormatting = true; FormatProgress = 0;
            StatusText = $"볼륨 {SelectedPartition.Name} 확장 중 ({ResizeExtendMb:N0} MB)...";
            try
            {
                string script = $"select volume {dl}\nextend size={ResizeExtendMb}\n";
                _auditLogService.Append("WARNING", "PARTITION", "0x4401", $"Extend started. Volume={SelectedPartition.Name}, MB={ResizeExtendMb}.");
                var task = RunDiskpartAsync(script);
                for (int i = 0; i <= 90 && !task.IsCompleted; i += 15) { FormatProgress = i; await Task.Delay(300); }
                var (ok, output) = await task;
                FormatProgress = 100;
                if (ok) { StatusText = $"볼륨 {SelectedPartition.Name} 확장 완료."; IsResizePanelVisible = false; await RefreshDisksAsync(); }
                else throw new Exception(output);
            }
            catch (Exception ex) { StatusText = $"확장 오류: {ex.Message}"; }
            finally { IsFormatting = false; }
        }

        private async void ConvertGptMbr()
        {
            var disk = OwnerDisk;
            if (disk == null || !CanConvertDiskStyle) return;
            var eraseService = new EraseService();
            try { eraseService.ValidateDestructiveTarget(disk); }
            catch (Exception ex) { StatusText = $"변환 차단: {ex.Message}"; return; }
            string target = (disk.Type == "NVMe" || disk.Partitions.Any(p => p.FileSystem == "FAT32" && p.IsBootPartition)) ? "MBR" : "GPT";
            var res = MessageBox.Show(
                $"경고: 디스크 {disk.Index}를 {target}으로 변환하면 모든 데이터가 완전히 삭제됩니다. 계속하시겠습니까?",
                "파티션 스타일 변환", MessageBoxButton.YesNo, MessageBoxImage.Error);
            if (res != MessageBoxResult.Yes) return;
            IsFormatting = true; FormatProgress = 0;
            StatusText = $"디스크 {disk.Index} {target} 변환 중...";
            try
            {
                string script = $"select disk {disk.Index}\nclean\nconvert {target.ToLower()}\n";
                _auditLogService.Append("WARNING", "PARTITION", "0x4201", $"Convert started. Disk={disk.Index}, Target={target}.");
                var task = RunDiskpartAsync(script);
                for (int i = 0; i <= 90 && !task.IsCompleted; i += 10) { FormatProgress = i; await Task.Delay(300); }
                var (ok, output) = await task;
                FormatProgress = 100;
                if (ok)
                {
                    StatusText = $"디스크 {disk.Index} {target} 변환 완료.";
                    _auditLogService.Append("INFO", "PARTITION", "0x4202", $"Convert done. Disk={disk.Index}, Target={target}.");
                    MessageBox.Show($"파티션 스타일이 {target}으로 변환되었습니다.", "변환 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    await RefreshDisksAsync();
                }
                else throw new Exception(output);
            }
            catch (Exception ex)
            {
                StatusText = $"변환 오류: {ex.Message}";
                _auditLogService.Append("ERROR", "PARTITION", "0x4203", $"Convert failed. Error={ex.Message}.");
            }
            finally { IsFormatting = false; }
        }
    }
}
