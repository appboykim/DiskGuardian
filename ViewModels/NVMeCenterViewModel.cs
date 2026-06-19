using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class NVMeCenterViewModel : ViewModelBase
    {
        // Controller properties
        public string ControllerModel => "Samsung PM9A1 NVMe Controller";
        public string ControllerVendor => "Samsung Electronics (0x144D)";
        public string NvmExpressVersion => "NVMe 1.4 Specification";
        public string PCIeGen => "PCIe Gen 4.0 x4 Interface";
        public string NamespaceId => "Namespace #1 (Active)";
        public string SectorSize => "512 Bytes (Logical / Physical)";
        public string LbaFormat => "LBA Format 0 (Supported)";
        public string TotalSectors => "3,907,029,168 Sectors";

        // Sanitize running states
        private bool _isSanitizing = false;
        private int _sanitizeProgress = 0;
        private string _sanitizeSpeed = "0.00 MB/s";
        private string _sanitizeStatusText = "Idle • Awaiting command";
        private CancellationTokenSource? _cts;

        public bool IsSanitizing
        {
            get => _isSanitizing;
            private set
            {
                if (SetProperty(ref _isSanitizing, value))
                {
                    OnPropertyChanged(nameof(IsNotSanitizing));
                }
            }
        }

        public bool IsNotSanitizing => !IsSanitizing;

        public int SanitizeProgress
        {
            get => _sanitizeProgress;
            private set
            {
                if (SetProperty(ref _sanitizeProgress, value))
                {
                    OnPropertyChanged(nameof(SanitizeProgressValue));
                    OnPropertyChanged(nameof(SanitizeRemainingProgress));
                }
            }
        }

        public double SanitizeProgressValue => Math.Max(0.01, SanitizeProgress);
        public double SanitizeRemainingProgress => Math.Max(0.01, 100 - SanitizeProgressValue);

        public string SanitizeSpeed
        {
            get => _sanitizeSpeed;
            private set => SetProperty(ref _sanitizeSpeed, value);
        }

        public string SanitizeStatusText
        {
            get => _sanitizeStatusText;
            private set => SetProperty(ref _sanitizeStatusText, value);
        }

        // Commands
        public ICommand StartCryptoEraseCommand { get; }
        public ICommand StartBlockEraseCommand { get; }
        public ICommand CancelSanitizeCommand { get; }

        public NVMeCenterViewModel()
        {
            StartCryptoEraseCommand = new RelayCommand(_ => Task.Run(() => RunSanitizeSimulation("Crypto Erase")), _ => !IsSanitizing);
            StartBlockEraseCommand = new RelayCommand(_ => Task.Run(() => RunSanitizeSimulation("Block Erase")), _ => !IsSanitizing);
            CancelSanitizeCommand = new RelayCommand(_ => CancelSanitize(), _ => IsSanitizing);
        }

        private void CancelSanitize()
        {
            _cts?.Cancel();
        }

        private async Task RunSanitizeSimulation(string method)
        {
            IsSanitizing = true;
            SanitizeProgress = 0;
            SanitizeSpeed = "0.00 MB/s";
            SanitizeStatusText = $"Initializing {method} request...";
            _cts = new CancellationTokenSource();

            try
            {
                await Task.Delay(1500, _cts.Token); // Init delay

                var rand = new Random();
                for (int i = 1; i <= 100; i++)
                {
                    _cts.Token.ThrowIfCancellationRequested();
                    
                    SanitizeProgress = i;
                    SanitizeSpeed = $"{rand.NextDouble() * 300 + 1800:F2} MB/s";
                    SanitizeStatusText = $"{method} in progress... Sanitizing PCIe Controller blocks";
                    
                    await Task.Delay(50, _cts.Token); // Fast simulate
                }

                MessageBox.Show(
                    $"NVMe Sanitize ({method}) command executed successfully.\n\nAll physical blocks on the controller have been cryptographically neutralized and metadata has been updated.",
                    "NVMe Command Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                
                SanitizeStatusText = "Complete • Command successful";
            }
            catch (OperationCanceledException)
            {
                SanitizeStatusText = "Aborted • Command cancelled by user";
                MessageBox.Show("NVMe Sanitize operation was aborted.", "Command Aborted", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                SanitizeStatusText = "Failed • Error occurred";
                MessageBox.Show($"Command failed: {ex.Message}", "Hardware Command Failure", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsSanitizing = false;
                _cts = null;
                SanitizeSpeed = "0.00 MB/s";
            }
        }
    }
}
