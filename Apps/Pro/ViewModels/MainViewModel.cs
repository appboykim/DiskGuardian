using System.Windows.Input;
using DiskGuardian.Core.MVVM;

namespace DiskGuardian.Pro.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private object _currentView;

        public object CurrentView
        {
            get => _currentView;
            set => SetProperty(ref _currentView, value);
        }

        private DashboardViewModel? _dashboardVM;
        private DiskManagerViewModel? _diskManagerVM;
        private NVMeCenterViewModel? _nvmeCenterVM;
        private SsdToolboxViewModel? _ssdToolboxVM;
        private SmartMonitorViewModel? _smartMonitorVM;
        private ReportsViewModel? _reportsVM;
        private LogsViewModel? _logsVM;
        private SettingsViewModel? _settingsVM;

        public ICommand ShowDashboardCommand { get; }
        public ICommand ShowDiskManagerCommand { get; }
        public ICommand ShowNVMeCenterCommand { get; }
        public ICommand ShowSsdToolboxCommand { get; }
        public ICommand ShowSmartMonitorCommand { get; }
        public ICommand ShowReportsCommand { get; }
        public ICommand ShowLogsCommand { get; }
        public ICommand ShowSettingsCommand { get; }

        public MainViewModel()
        {
            _dashboardVM = new DashboardViewModel();
            _currentView = _dashboardVM;

            ShowDashboardCommand    = new RelayCommand(_ => CurrentView = _dashboardVM);
            ShowDiskManagerCommand  = new RelayCommand(_ => CurrentView = (_diskManagerVM  ??= new DiskManagerViewModel()));
            ShowNVMeCenterCommand   = new RelayCommand(_ => CurrentView = (_nvmeCenterVM   ??= new NVMeCenterViewModel()));
            ShowSsdToolboxCommand   = new RelayCommand(_ => CurrentView = (_ssdToolboxVM   ??= new SsdToolboxViewModel()));
            ShowSmartMonitorCommand = new RelayCommand(_ => CurrentView = (_smartMonitorVM ??= new SmartMonitorViewModel()));
            ShowReportsCommand      = new RelayCommand(_ => CurrentView = (_reportsVM      ??= new ReportsViewModel()));
            ShowLogsCommand         = new RelayCommand(_ => CurrentView = (_logsVM         ??= new LogsViewModel()));
            ShowSettingsCommand     = new RelayCommand(_ => CurrentView = (_settingsVM     ??= new SettingsViewModel()));
        }
    }
}
