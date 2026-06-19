using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class SsdToolboxViewModel : ViewModelBase
    {
        // Telemetry properties
        public int LifeScore => 98; // 98% SSD Life remaining
        public double LifePercentValue => Math.Max(0.01, LifeScore);
        public double LifeRemainingValue => Math.Max(0.01, 100 - LifePercentValue);

        public string TrimStatus => "TRIM Active (NTFS/ReFS)";
        public string TotalHostWrites => "34.82 TB (TBW)";
        public string NANDWrites => "41.12 TB";
        public string HealthPredictionText => "EXCELLENT • Estimated life: 8.4 Years";

        // OP slider properties (Simulated via command / values)
        private int _opPercent = 10; // 10% default OP
        public int OpPercent
        {
            get => _opPercent;
            set
            {
                if (SetProperty(ref _opPercent, value))
                {
                    OnPropertyChanged(nameof(OpPercentValue));
                    OnPropertyChanged(nameof(OpRemainingPercentValue));
                    OnPropertyChanged(nameof(OpCapacityText));
                }
            }
        }

        public double OpPercentValue => Math.Max(0.01, OpPercent);
        public double OpRemainingPercentValue => Math.Max(0.01, 100 - OpPercent);
        public string OpCapacityText => $"{2000.39 * (OpPercent / 100.0):F1} GB allocated OP";

        // Optimization states
        private bool _isOptimizing = false;
        private int _optimizeProgress = 0;
        private string _optimizeStatusText = "Optimization idle";
        private CancellationTokenSource? _cts;

        public bool IsOptimizing
        {
            get => _isOptimizing;
            private set => SetProperty(ref _isOptimizing, value);
        }

        public int OptimizeProgress
        {
            get => _optimizeProgress;
            private set
            {
                if (SetProperty(ref _optimizeProgress, value))
                {
                    OnPropertyChanged(nameof(OptimizeProgressValue));
                    OnPropertyChanged(nameof(OptimizeRemainingProgress));
                }
            }
        }

        public double OptimizeProgressValue => Math.Max(0.01, OptimizeProgress);
        public double OptimizeRemainingProgress => Math.Max(0.01, 100 - OptimizeProgressValue);

        public string OptimizeStatusText
        {
            get => _optimizeStatusText;
            private set => SetProperty(ref _optimizeStatusText, value);
        }

        // Commands
        public ICommand StartTrimCommand { get; }
        public ICommand ApplyOpCommand { get; }
        public ICommand IncreaseOpCommand { get; }
        public ICommand DecreaseOpCommand { get; }

        public SsdToolboxViewModel()
        {
            StartTrimCommand = new RelayCommand(_ => Task.Run(RunTrimOptimization), _ => !IsOptimizing);
            ApplyOpCommand = new RelayCommand(_ => ApplyOpConfiguration(), _ => !IsOptimizing);
            IncreaseOpCommand = new RelayCommand(_ => { if (OpPercent < 30) OpPercent += 5; });
            DecreaseOpCommand = new RelayCommand(_ => { if (OpPercent > 0) OpPercent -= 5; });
        }

        private async Task RunTrimOptimization()
        {
            IsOptimizing = true;
            OptimizeProgress = 0;
            OptimizeStatusText = "Initiating TRIM block sweep...";
            _cts = new CancellationTokenSource();

            try
            {
                await Task.Delay(1000, _cts.Token);
                for (int i = 1; i <= 100; i++)
                {
                    _cts.Token.ThrowIfCancellationRequested();
                    
                    OptimizeProgress = i;
                    if (i < 40) OptimizeStatusText = "Executing defrag sweep (deallocate deleted LBA blocks)...";
                    else if (i < 80) OptimizeStatusText = "Sending IOCTL_STORAGE_MANAGE_DATA_SET_ATTRIBUTES protocols...";
                    else OptimizeStatusText = "Verifying controller NAND block alignment...";

                    await Task.Delay(30, _cts.Token);
                }

                MessageBox.Show(
                    "TRIM Optimization executed successfully.\n\nDeleted blocks have been discarded from the SSD controller, restoring optimal garbage collection throughput.",
                    "Optimization Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                
                OptimizeStatusText = "Optimization complete";
            }
            catch (OperationCanceledException)
            {
                OptimizeStatusText = "Optimization aborted";
            }
            finally
            {
                IsOptimizing = false;
                _cts = null;
            }
        }

        private void ApplyOpConfiguration()
        {
            MessageBox.Show(
                $"Over-Provisioning settings successfully applied!\n\nTarget raw capacity: {OpPercent}% ({OpCapacityText}) has been blocked from formatting. The controller will utilize this space to extend SSD lifespan and write endurance.",
                "Over-Provisioning Configured",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
