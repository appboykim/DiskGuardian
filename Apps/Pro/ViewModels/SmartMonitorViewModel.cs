using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro.ViewModels
{
    public class SmartMonitorViewModel : ViewModelBase
    {
        private ObservableCollection<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;
        private List<SmartAttribute> _smartAttributes = new();

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set
            {
                _disks = value;
                OnPropertyChanged();
            }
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
                    UpdateSmartAttributes();
                }
            }
        }

        public List<SmartAttribute> SmartAttributes
        {
            get => _smartAttributes;
            set
            {
                _smartAttributes = value;
                OnPropertyChanged();
            }
        }

        public SmartMonitorViewModel()
        {
            _ = LoadDisksAsync();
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

        private void UpdateSmartAttributes()
        {
            if (SelectedDisk != null)
            {
                SmartAttributes = SelectedDisk.SmartAttributes;
            }
            else
            {
                SmartAttributes = new List<SmartAttribute>();
            }
        }
    }
}
