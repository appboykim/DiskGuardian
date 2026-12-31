using System.Collections.ObjectModel;
using System.Windows.Input;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Backup.ViewModels
{
    public class BackupViewModel : ViewModelBase
    {
        private ObservableCollection<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;
        private string _statusText = "준비됨";
        private bool _isBusy;

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set => SetProperty(ref _disks, value);
        }

        public DiskInfo? SelectedDisk
        {
            get => _selectedDisk;
            set => SetProperty(ref _selectedDisk, value);
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            set { SetProperty(ref _isBusy, value); OnPropertyChanged(nameof(IsNotBusy)); }
        }

        public bool IsNotBusy => !_isBusy;

        public ICommand RefreshDisksCommand { get; }

        public BackupViewModel()
        {
            RefreshDisksCommand = new RelayCommand(async _ => await LoadDisksAsync());
            _ = LoadDisksAsync();
        }

        private async System.Threading.Tasks.Task LoadDisksAsync()
        {
            IsBusy = true;
            StatusText = "디스크 목록 로딩 중...";
            try
            {
                var disks = await DiskCache.Instance.GetDisksAsync();
                Disks = new ObservableCollection<DiskInfo>(disks);
                StatusText = $"디스크 {Disks.Count}개 발견";
            }
            finally { IsBusy = false; }
        }
    }
}
