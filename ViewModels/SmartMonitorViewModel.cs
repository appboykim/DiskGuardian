using System.Collections.Generic;
using System.Collections.ObjectModel;
using DiskGuardian.MVVM;
using DiskGuardian.Models;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class SmartMonitorViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private ObservableCollection<DiskInfo> _disks;
        private DiskInfo _selectedDisk;
        private List<SmartAttribute> _smartAttributes;

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set
            {
                _disks = value;
                OnPropertyChanged();
            }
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
            _diskService = new DiskService();
            LoadDisks();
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
