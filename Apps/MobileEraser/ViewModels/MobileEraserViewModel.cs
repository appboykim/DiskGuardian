using System.Collections.ObjectModel;
using System.Windows.Input;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;

namespace DiskGuardian.MobileEraser.ViewModels
{
    public class DeviceEntry : ViewModelBase
    {
        public string DeviceId { get; init; } = string.Empty;
        public string Model { get; init; } = string.Empty;
        public string Platform { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
    }

    public class MobileEraserViewModel : ViewModelBase
    {
        private ObservableCollection<DeviceEntry> _devices = new();
        private DeviceEntry? _selectedDevice;
        private string _statusText = "ADB 디바이스 스캔 대기 중...";
        private bool _isBusy;

        public ObservableCollection<DeviceEntry> Devices
        {
            get => _devices;
            set => SetProperty(ref _devices, value);
        }

        public DeviceEntry? SelectedDevice
        {
            get => _selectedDevice;
            set => SetProperty(ref _selectedDevice, value);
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

        public ICommand ScanDevicesCommand { get; }

        public MobileEraserViewModel()
        {
            ScanDevicesCommand = new RelayCommand(_ => ScanDevices());
        }

        private void ScanDevices()
        {
            StatusText = "ADB 디바이스 검색 중... (개발 예정)";
        }
    }
}
