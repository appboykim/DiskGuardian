using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private object _currentView;

        public object CurrentView
        {
            get => _currentView;
            set => SetProperty(ref _currentView, value);
        }

        // Lazily instantiated — created only on first navigation to that screen
        private DashboardViewModel? _dashboardVM;
        private DiskManagerViewModel? _diskManagerVM;
        private SecureEraseViewModel? _secureEraseVM;
        private NVMeCenterViewModel? _nvmeCenterVM;
        private SsdToolboxViewModel? _ssdToolboxVM;
        private SmartMonitorViewModel? _smartMonitorVM;
        private BenchmarkLabViewModel? _benchmarkLabVM;
        private PartitionManagerViewModel? _partitionManagerVM;
        private CloneCenterViewModel? _cloneCenterVM;
        private WinpeBuilderViewModel? _winpeBuilderVM;
        private ReportsViewModel? _reportsVM;
        private LogsViewModel? _logsVM;
        private SettingsViewModel? _settingsVM;

        public ICommand ShowDashboardCommand { get; }
        public ICommand ShowDiskManagerCommand { get; }
        public ICommand ShowSecureEraseCommand { get; }
        public ICommand ShowNVMeCenterCommand { get; }
        public ICommand ShowSsdToolboxCommand { get; }
        public ICommand ShowSmartMonitorCommand { get; }
        public ICommand ShowBenchmarkLabCommand { get; }
        public ICommand ShowPartitionManagerCommand { get; }
        public ICommand ShowCloneCenterCommand { get; }
        public ICommand ShowWinpeBuilderCommand { get; }
        public ICommand ShowReportsCommand { get; }
        public ICommand ShowLogsCommand { get; }
        public ICommand ShowSettingsCommand { get; }

        public MainViewModel()
        {
            // Only Dashboard is created eagerly — it's the startup screen
            _dashboardVM = new DashboardViewModel();
            _currentView = _dashboardVM;

            ShowDashboardCommand    = new RelayCommand(_ => CurrentView = _dashboardVM);
            ShowDiskManagerCommand  = new RelayCommand(_ => CurrentView = (_diskManagerVM  ??= new DiskManagerViewModel()));
            ShowSecureEraseCommand  = new RelayCommand(_ => CurrentView = (_secureEraseVM  ??= new SecureEraseViewModel()));
            ShowNVMeCenterCommand   = new RelayCommand(_ => CurrentView = (_nvmeCenterVM   ??= new NVMeCenterViewModel()));
            ShowSsdToolboxCommand   = new RelayCommand(_ => CurrentView = (_ssdToolboxVM   ??= new SsdToolboxViewModel()));
            ShowSmartMonitorCommand = new RelayCommand(_ => CurrentView = (_smartMonitorVM ??= new SmartMonitorViewModel()));
            ShowBenchmarkLabCommand = new RelayCommand(_ => CurrentView = (_benchmarkLabVM ??= new BenchmarkLabViewModel()));
            ShowPartitionManagerCommand = new RelayCommand(_ => CurrentView = (_partitionManagerVM ??= new PartitionManagerViewModel()));
            ShowCloneCenterCommand  = new RelayCommand(_ => CurrentView = (_cloneCenterVM  ??= new CloneCenterViewModel()));
            ShowWinpeBuilderCommand = new RelayCommand(_ => CurrentView = (_winpeBuilderVM ??= new WinpeBuilderViewModel()));
            ShowReportsCommand      = new RelayCommand(_ => CurrentView = (_reportsVM      ??= new ReportsViewModel()));
            ShowLogsCommand         = new RelayCommand(_ => CurrentView = (_logsVM         ??= new LogsViewModel()));
            ShowSettingsCommand     = new RelayCommand(_ => CurrentView = (_settingsVM     ??= new SettingsViewModel()));
        }
    }
}
