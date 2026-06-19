using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Models;
using DiskGuardian.MVVM;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class SecureEraseViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private readonly EraseService _eraseService;
        private List<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;
        private string _confirmText = string.Empty;
        private CancellationTokenSource? _cts;
        private int _eraseMethod = 2; // 0: Quick, 1: Zero, 2: DoD
        
        // Progress States
        private bool _isEraseRunning = false;
        private int _eraseProgress = 0;
        private string _eraseSpeed = "0.00 MB/s";
        private string _eraseEta = "--:--";
        private string _elapsedTime = "00:00";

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
                    UpdateEraseButtonState();
                }
            }
        }

        public string ConfirmText
        {
            get => _confirmText;
            set
            {
                if (SetProperty(ref _confirmText, value))
                {
                    UpdateEraseButtonState();
                }
            }
        }

        public bool HasSelection => SelectedDisk != null;
        public bool HasVerifiedEraseTarget => SelectedDisk is { IsRealDevice: true, IsSystemDisk: false } &&
                                              SelectedDisk.Partitions.Count > 0;

        public int EraseMethod
        {
            get => _eraseMethod;
            set
            {
                if (SetProperty(ref _eraseMethod, value))
                {
                    OnPropertyChanged(nameof(IsQuickEraseSelected));
                    OnPropertyChanged(nameof(IsZeroFillSelected));
                    OnPropertyChanged(nameof(IsDoDWipeSelected));
                }
            }
        }

        public bool IsQuickEraseSelected
        {
            get => _eraseMethod == 0;
            set { if (value) EraseMethod = 0; }
        }

        public bool IsZeroFillSelected
        {
            get => _eraseMethod == 1;
            set { if (value) EraseMethod = 1; }
        }

        public bool IsDoDWipeSelected
        {
            get => _eraseMethod == 2;
            set { if (value) EraseMethod = 2; }
        }

        private bool _isEraseEnabled = false;
        public bool IsEraseEnabled
        {
            get => _isEraseEnabled;
            private set => SetProperty(ref _isEraseEnabled, value);
        }

        public bool IsEraseRunning
        {
            get => _isEraseRunning;
            private set
            {
                if (SetProperty(ref _isEraseRunning, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public int EraseProgress
        {
            get => _eraseProgress;
            private set
            {
                if (SetProperty(ref _eraseProgress, value))
                {
                    OnPropertyChanged(nameof(EraseProgressValue));
                    OnPropertyChanged(nameof(EraseRemainingProgress));
                }
            }
        }

        public double EraseProgressValue => System.Math.Max(0.01, EraseProgress);
        public double EraseRemainingProgress => System.Math.Max(0.01, 100 - EraseProgressValue);

        public string EraseSpeed
        {
            get => _eraseSpeed;
            private set => SetProperty(ref _eraseSpeed, value);
        }

        public string EraseEta
        {
            get => _eraseEta;
            private set => SetProperty(ref _eraseEta, value);
        }

        public string ElapsedTime
        {
            get => _elapsedTime;
            private set => SetProperty(ref _elapsedTime, value);
        }

        // Commands
        public ICommand StartEraseCommand { get; }
        public ICommand CancelEraseCommand { get; }

        public SecureEraseViewModel()
        {
            _diskService = new DiskService();
            _eraseService = new EraseService();
            StartEraseCommand = new RelayCommand(_ => StartSecureWipe(), _ => IsEraseEnabled && !IsEraseRunning);
            CancelEraseCommand = new RelayCommand(_ => CancelErase(), _ => IsEraseRunning);
            LoadData();
        }

        public void LoadData()
        {
            Disks = _diskService.GetDisks();
            SelectedDisk = Disks.FirstOrDefault();
        }

        private void UpdateEraseButtonState()
        {
            OnPropertyChanged(nameof(HasVerifiedEraseTarget));
            IsEraseEnabled = HasVerifiedEraseTarget && ConfirmText.Equals("ERASE", StringComparison.Ordinal);
            CommandManager.InvalidateRequerySuggested();
        }

        private void CancelErase()
        {
            _cts?.Cancel();
        }

        private async void StartSecureWipe()
        {
            if (SelectedDisk == null) return;

            try
            {
                _eraseService.ValidateDestructiveTarget(SelectedDisk);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Target Protection Active", MessageBoxButton.OK, MessageBoxImage.Hand);
                ConfirmText = string.Empty;
                return;
            }

            IsEraseRunning = true;
            EraseProgress = 0;
            _cts = new CancellationTokenSource();

            var progress = new Progress<WipeProgressReport>(report =>
            {
                EraseProgress = report.Percent;
                EraseSpeed = report.SpeedText;
                EraseEta = report.EtaText;
                ElapsedTime = report.ElapsedTimeText;
            });

            try
            {
                string methodString = "DoD 3-Pass";
                if (EraseMethod == 0) methodString = "Quick Erase";
                else if (EraseMethod == 1) methodString = "Zero Fill";

                await _eraseService.WipeDiskAsync(SelectedDisk, methodString, progress, _cts.Token);
                
                MessageBox.Show(
                    $"Secure Erase completed successfully for drive:\n{SelectedDisk.Model}\n\nAll data has been permanently destroyed according to sanitization algorithms.",
                    "Wipe Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                MessageBox.Show("Disk sanitization was aborted by user request.", "Wipe Aborted", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Wipe failed: {ex.Message}", "Error occurred", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsEraseRunning = false;
                ConfirmText = string.Empty;
                UpdateEraseButtonState();
                _cts = null;
            }
        }
    }
}
