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

        // Sub ViewModels (13 items)
        public DashboardViewModel DashboardVM { get; }
        public DiskManagerViewModel DiskManagerVM { get; }
        public SecureEraseViewModel SecureEraseVM { get; }
        public NVMeCenterViewModel NVMeCenterVM { get; }
        public SsdToolboxViewModel SsdToolboxVM { get; }
        public SmartMonitorViewModel SmartMonitorVM { get; }
        public BenchmarkLabViewModel BenchmarkLabVM { get; }
        public PartitionManagerViewModel PartitionManagerVM { get; }
        public CloneCenterViewModel CloneCenterVM { get; }
        public WinpeBuilderViewModel WinpeBuilderVM { get; }
        public ReportsViewModel ReportsVM { get; }
        public LogsViewModel LogsVM { get; }
        public SettingsViewModel SettingsVM { get; }

        // Commands (13 items)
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
            // Initialize ViewModels
            DashboardVM = new DashboardViewModel();
            DiskManagerVM = new DiskManagerViewModel();
            SecureEraseVM = new SecureEraseViewModel();
            NVMeCenterVM = new NVMeCenterViewModel();
            SsdToolboxVM = new SsdToolboxViewModel();
            SmartMonitorVM = new SmartMonitorViewModel();
            BenchmarkLabVM = new BenchmarkLabViewModel();
            PartitionManagerVM = new PartitionManagerViewModel();
            CloneCenterVM = new CloneCenterViewModel();
            WinpeBuilderVM = new WinpeBuilderViewModel();
            ReportsVM = new ReportsViewModel();
            LogsVM = new LogsViewModel();
            SettingsVM = new SettingsViewModel();

            // Set default view
            _currentView = DashboardVM;

            // Initialize Commands
            ShowDashboardCommand = new RelayCommand(_ => CurrentView = DashboardVM);
            ShowDiskManagerCommand = new RelayCommand(_ => CurrentView = DiskManagerVM);
            ShowSecureEraseCommand = new RelayCommand(_ => CurrentView = SecureEraseVM);
            ShowNVMeCenterCommand = new RelayCommand(_ => CurrentView = NVMeCenterVM);
            ShowSsdToolboxCommand = new RelayCommand(_ => CurrentView = SsdToolboxVM);
            ShowSmartMonitorCommand = new RelayCommand(_ => CurrentView = SmartMonitorVM);
            ShowBenchmarkLabCommand = new RelayCommand(_ => CurrentView = BenchmarkLabVM);
            ShowPartitionManagerCommand = new RelayCommand(_ => CurrentView = PartitionManagerVM);
            ShowCloneCenterCommand = new RelayCommand(_ => CurrentView = CloneCenterVM);
            ShowWinpeBuilderCommand = new RelayCommand(_ => CurrentView = WinpeBuilderVM);
            ShowReportsCommand = new RelayCommand(_ => CurrentView = ReportsVM);
            ShowLogsCommand = new RelayCommand(_ => CurrentView = LogsVM);
            ShowSettingsCommand = new RelayCommand(_ => CurrentView = SettingsVM);
        }
    }
}
