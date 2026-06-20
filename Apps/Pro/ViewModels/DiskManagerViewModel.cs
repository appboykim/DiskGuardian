using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro.ViewModels
{
    public class DiskManagerViewModel : ViewModelBase
    {
        private List<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;

        public List<DiskInfo> Disks
        {
            get => _disks;
            private set => SetProperty(ref _disks, value);
        }

        public DiskInfo? SelectedDisk
        {
            get => _selectedDisk;
            set
            {
                if (SetProperty(ref _selectedDisk, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    OnPropertyChanged(nameof(PartitionLayoutText));
                }
            }
        }

        public bool HasSelection => SelectedDisk != null;

        public string PartitionLayoutText => SelectedDisk != null 
            ? $"Disk {SelectedDisk.Index} | Basic / GPT" 
            : "No Disk Selected";

        public DiskManagerViewModel()
        {
            _ = LoadDataAsync();
        }

        public async Task LoadDataAsync()
        {
            Disks = await DiskCache.Instance.GetDisksAsync();
            SelectedDisk = Disks.FirstOrDefault();
        }
    }
}
