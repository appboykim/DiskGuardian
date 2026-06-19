using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;
using DiskGuardian.Models;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class PartitionManagerViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private ObservableCollection<DiskInfo> _disks;
        private DiskInfo _selectedDisk;
        private PartitionInfo _selectedPartition;
        
        private bool _isFormatting;
        private int _formatProgress;
        private string _statusText = "Ready";

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set { _disks = value; OnPropertyChanged(); }
        }

        public DiskInfo SelectedDisk
        {
            get => _selectedDisk;
            set 
            { 
                if (_selectedDisk != value)
                {
                    _selectedDisk = value; 
                    OnPropertyChanged(); 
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

        public PartitionInfo SelectedPartition
        {
            get => _selectedPartition;
            set 
            { 
                _selectedPartition = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsSystemPartition));
                OnPropertyChanged(nameof(CanFormatPartition));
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

        public bool IsSystemPartition
        {
            get
            {
                if (SelectedPartition == null) return false;
                string name = SelectedPartition.Name.ToUpper();
                string label = SelectedPartition.Label.ToUpper();
                return name.Contains("C:") || name.Contains("EFI") || label.Contains("SYSTEM") || label.Contains("OS") || label.Contains("WINDOWS");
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
                    if (name.Contains("C:") || name.Contains("EFI") || label.Contains("SYSTEM")) return false;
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

        public PartitionManagerViewModel()
        {
            _diskService = new DiskService();
            LoadDisks();
            FormatPartitionCommand = new RelayCommand(o => FormatPartition(), o => CanFormatPartition);
            DeletePartitionCommand = new RelayCommand(o => DeletePartition(), o => CanDeletePartition);
            ConvertGptMbrCommand = new RelayCommand(o => ConvertGptMbr(), o => CanConvertDiskStyle);
        }

        private void LoadDisks()
        {
            var diskList = _diskService.GetDisks();
            Disks = new ObservableCollection<DiskInfo>(diskList);
            if (Disks.Count > 0)
            {
                SelectedDisk = Disks[0];
            }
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

        private async void FormatPartition()
        {
            if (SelectedPartition == null || IsSystemPartition) return;

            IsFormatting = true;
            FormatProgress = 0;
            StatusText = $"Formatting Volume {SelectedPartition.Name} ({SelectedPartition.FileSystem})...";

            try
            {
                for (int i = 0; i <= 100; i += 10)
                {
                    FormatProgress = i;
                    await Task.Delay(300);
                }
                StatusText = $"Volume {SelectedPartition.Name} Formatted Successfully.";
            }
            catch (Exception ex)
            {
                StatusText = $"Format Error: {ex.Message}";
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
                IsFormatting = true;
                FormatProgress = 0;
                StatusText = $"Deleting partition volume {SelectedPartition.Name}...";

                try
                {
                    for (int i = 0; i <= 100; i += 20)
                    {
                        FormatProgress = i;
                        await Task.Delay(250);
                    }
                    StatusText = $"Volume {SelectedPartition.Name} deleted. Space returned to unallocated reservoir.";
                    MessageBox.Show($"Partition volume {SelectedPartition.Name} has been successfully deleted.", "Volume Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    StatusText = $"Deletion Error: {ex.Message}";
                }
                finally
                {
                    IsFormatting = false;
                }
            }
        }

        private async void ConvertGptMbr()
        {
            if (SelectedDisk == null || !CanConvertDiskStyle) return;

            string targetStyle = SelectedDisk.Type == "NVMe" ? "GPT" : "MBR (Legacy)";
            string newStyle = targetStyle == "GPT" ? "MBR" : "GPT";

            var result = MessageBox.Show($"Confirm converting partition table style of Disk {SelectedDisk.Index} from {targetStyle} to {newStyle}?\nThis simulation will update layout headers.",
                "Convert Partition Table", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                IsFormatting = true;
                FormatProgress = 0;
                StatusText = $"Rewriting disk headers to {newStyle} partition style...";

                try
                {
                    for (int i = 0; i <= 100; i += 25)
                    {
                        FormatProgress = i;
                        await Task.Delay(300);
                    }
                    StatusText = $"Disk {SelectedDisk.Index} successfully converted to {newStyle}.";
                    MessageBox.Show($"Disk partition table format successfully converted to {newStyle}.", "Conversion Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    StatusText = $"Conversion Error: {ex.Message}";
                }
                finally
                {
                    IsFormatting = false;
                }
            }
        }
    }
}
