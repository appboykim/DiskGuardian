using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using DiskGuardian.MVVM;
using DiskGuardian.Models;
using DiskGuardian.Services;

namespace DiskGuardian.ViewModels
{
    public class BenchmarkLabViewModel : ViewModelBase
    {
        private readonly DiskService _diskService;
        private readonly AuditLogService _auditLogService;
        private ObservableCollection<DiskInfo> _disks = new();
        private DiskInfo? _selectedDisk;
        
        private bool _isTesting;
        private string _testStatusText = "Ready to start benchmark";
        private int _overallProgress;
        
        // Speed Display Properties
        private double _seqReadSpeed;
        private double _seqWriteSpeed;
        private double _ranReadSpeed;
        private double _ranWriteSpeed;

        // Custom Progress bar support
        public double ProgressValue => _overallProgress;
        public double RemainingProgress => Math.Max(0.01, 100 - _overallProgress);

        // Custom Progress bar support for speeds
        public double SeqReadPercent => Math.Min(100, Math.Max(0.01, (SeqReadSpeed / GetTargetSpeed("SeqRead")) * 100));
        public double SeqReadRemaining => Math.Max(0.01, 100 - SeqReadPercent);

        public double SeqWritePercent => Math.Min(100, Math.Max(0.01, (SeqWriteSpeed / GetTargetSpeed("SeqWrite")) * 100));
        public double SeqWriteRemaining => Math.Max(0.01, 100 - SeqWritePercent);

        public double RanReadPercent => Math.Min(100, Math.Max(0.01, (RanReadSpeed / GetTargetSpeed("RanRead")) * 100));
        public double RanReadRemaining => Math.Max(0.01, 100 - RanReadPercent);

        public double RanWritePercent => Math.Min(100, Math.Max(0.01, (RanWriteSpeed / GetTargetSpeed("RanWrite")) * 100));
        public double RanWriteRemaining => Math.Max(0.01, 100 - RanWritePercent);

        private double GetTargetSpeed(string testType)
        {
            if (SelectedDisk == null) return 100;
            bool isNvme = SelectedDisk.Type == "NVMe";
            bool isHdd = SelectedDisk.Type == "HDD";

            return testType switch
            {
                "SeqRead" => isNvme ? 7000 : (isHdd ? 185 : 550),
                "SeqWrite" => isNvme ? 6400 : (isHdd ? 175 : 500),
                "RanRead" => isNvme ? 850 : (isHdd ? 2.1 : 95),
                "RanWrite" => isNvme ? 680 : (isHdd ? 1.8 : 85),
                _ => 100
            };
        }

        private ObservableCollection<BenchmarkResult> _history;
        private CancellationTokenSource? _cts;

        public ObservableCollection<DiskInfo> Disks
        {
            get => _disks;
            set { _disks = value; OnPropertyChanged(); }
        }

        public DiskInfo? SelectedDisk
        {
            get => _selectedDisk;
            set
            {
                _selectedDisk = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SeqReadPercent));
                OnPropertyChanged(nameof(SeqWritePercent));
                OnPropertyChanged(nameof(RanReadPercent));
                OnPropertyChanged(nameof(RanWritePercent));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsTesting
        {
            get => _isTesting;
            set 
            { 
                _isTesting = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotTesting));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsNotTesting => !IsTesting;

        public string TestStatusText
        {
            get => _testStatusText;
            set { _testStatusText = value; OnPropertyChanged(); }
        }

        public int OverallProgress
        {
            get => _overallProgress;
            set 
            { 
                _overallProgress = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressValue));
                OnPropertyChanged(nameof(RemainingProgress));
            }
        }

        public double SeqReadSpeed
        {
            get => _seqReadSpeed;
            set 
            { 
                _seqReadSpeed = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(SeqReadPercent));
                OnPropertyChanged(nameof(SeqReadRemaining));
            }
        }

        public double SeqWriteSpeed
        {
            get => _seqWriteSpeed;
            set 
            { 
                _seqWriteSpeed = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(SeqWritePercent));
                OnPropertyChanged(nameof(SeqWriteRemaining));
            }
        }

        public double RanReadSpeed
        {
            get => _ranReadSpeed;
            set 
            { 
                _ranReadSpeed = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(RanReadPercent));
                OnPropertyChanged(nameof(RanReadRemaining));
            }
        }

        public double RanWriteSpeed
        {
            get => _ranWriteSpeed;
            set 
            { 
                _ranWriteSpeed = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(RanWritePercent));
                OnPropertyChanged(nameof(RanWriteRemaining));
            }
        }

        public ObservableCollection<BenchmarkResult> History
        {
            get => _history;
            set { _history = value; OnPropertyChanged(); }
        }

        public ICommand StartBenchmarkCommand { get; }
        public ICommand CancelBenchmarkCommand { get; }

        public BenchmarkLabViewModel()
        {
            _diskService = new DiskService();
            _auditLogService = new AuditLogService();
            _history = new ObservableCollection<BenchmarkResult>();
            History = _history;
            LoadDisks();

            StartBenchmarkCommand = new RelayCommand(o => _ = StartBenchmarkAsync(), o => !IsTesting && SelectedDisk != null);
            CancelBenchmarkCommand = new RelayCommand(o => CancelBenchmark(), o => IsTesting);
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

        private async Task StartBenchmarkAsync()
        {
            if (SelectedDisk == null) return;

            if (!TryCreateBenchmarkTarget(SelectedDisk, out string driveLetter, out string testFilePath, out string validationError))
            {
                TestStatusText = validationError;
                _auditLogService.Append("WARNING", "BENCHMARK", "0x7002",
                    $"Benchmark blocked for disk {SelectedDisk.Index} ({SelectedDisk.Model}). Reason={validationError}");
                return;
            }

            IsTesting = true;
            OverallProgress = 0;
            SeqReadSpeed = 0;
            SeqWriteSpeed = 0;
            RanReadSpeed = 0;
            RanWriteSpeed = 0;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            try
            {
                _auditLogService.Append("INFO", "BENCHMARK", "0x7000",
                    $"Benchmark started on disk {SelectedDisk.Index} ({SelectedDisk.Model}) at {driveLetter}:.");

                var rand = new Random();

                // Prepare 4MB dummy block data for Sequential I/O
                byte[] dummyData = new byte[4 * 1024 * 1024]; 
                rand.NextBytes(dummyData);

                // 1. Sequential Write Test
                TestStatusText = $"Measuring Sequential Write Speed on {driveLetter}:...";
                long seqWriteTotal = 64 * 1024 * 1024; // 64 MB Test File size
                long written = 0;

                var stopwatch = Stopwatch.StartNew();
                using (var fs = new FileStream(testFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 4 * 1024 * 1024, FileOptions.WriteThrough | FileOptions.Asynchronous))
                {
                    while (written < seqWriteTotal)
                    {
                        token.ThrowIfCancellationRequested();
                        int bytesToWrite = (int)Math.Min(dummyData.Length, seqWriteTotal - written);
                        await fs.WriteAsync(dummyData.AsMemory(0, bytesToWrite), token);
                        written += bytesToWrite;

                        double elapsedSec = stopwatch.Elapsed.TotalSeconds;
                        SeqWriteSpeed = Math.Round(elapsedSec > 0 ? (written / 1024.0 / 1024.0) / elapsedSec : 0, 1);
                        OverallProgress = (int)((written / (double)seqWriteTotal) * 25);

                        await Task.Delay(50, token); // Prevent rendering flickers
                    }
                }
                stopwatch.Stop();
                SeqWriteSpeed = Math.Round((seqWriteTotal / 1024.0 / 1024.0) / stopwatch.Elapsed.TotalSeconds, 1);

                // 2. Sequential Read Test
                TestStatusText = $"Measuring Sequential Read Speed on {driveLetter}:...";
                long read = 0;
                stopwatch.Restart();
                using (var fs = new FileStream(testFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4 * 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    byte[] readBuffer = new byte[4 * 1024 * 1024];
                    while (read < seqWriteTotal)
                    {
                        token.ThrowIfCancellationRequested();
                        int bytesToRead = (int)Math.Min(readBuffer.Length, seqWriteTotal - read);
                        int bytesRead = await fs.ReadAsync(readBuffer.AsMemory(0, bytesToRead), token);
                        if (bytesRead <= 0) break;
                        read += bytesRead;

                        double elapsedSec = stopwatch.Elapsed.TotalSeconds;
                        SeqReadSpeed = Math.Round(elapsedSec > 0 ? (read / 1024.0 / 1024.0) / elapsedSec : 0, 1);
                        OverallProgress = 25 + (int)((read / (double)seqWriteTotal) * 25);

                        await Task.Delay(50, token);
                    }
                }
                stopwatch.Stop();
                SeqReadSpeed = Math.Round((seqWriteTotal / 1024.0 / 1024.0) / stopwatch.Elapsed.TotalSeconds, 1);

                // 3. Random 4K Write Test
                TestStatusText = "Measuring Random 4K Write Speed...";
                byte[] randomBuffer = new byte[4096]; // 4 KB Block
                rand.NextBytes(randomBuffer);
                int randomWritesCount = 500; 
                long totalRanWriteBytes = randomWritesCount * 4096;

                stopwatch.Restart();
                using (var fs = new FileStream(testFilePath, FileMode.Open, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough | FileOptions.RandomAccess | FileOptions.Asynchronous))
                {
                    for (int i = 0; i < randomWritesCount; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        long offset = (long)(rand.NextDouble() * (seqWriteTotal - 4096));
                        try
                        {
                            fs.Seek(offset, SeekOrigin.Begin);
                            await fs.WriteAsync(randomBuffer.AsMemory(0, randomBuffer.Length), token);
                        }
                        catch (IOException ioEx)
                        {
                            throw new IOException($"Random 4K write failed at offset {offset} — the volume may be read-only or have insufficient space. Detail: {ioEx.Message}", ioEx);
                        }

                        double elapsedSec = stopwatch.Elapsed.TotalSeconds;
                        RanWriteSpeed = Math.Round(elapsedSec > 0 ? ((i + 1) * 4096 / 1024.0 / 1024.0) / elapsedSec : 0, 2);
                        OverallProgress = 50 + (int)(((i + 1) / (double)randomWritesCount) * 25);

                        if (i % 25 == 0) await Task.Delay(20, token);
                    }
                }
                stopwatch.Stop();
                RanWriteSpeed = Math.Round((totalRanWriteBytes / 1024.0 / 1024.0) / stopwatch.Elapsed.TotalSeconds, 2);

                // 4. Random 4K Read Test
                TestStatusText = "Measuring Random 4K Read Speed...";
                stopwatch.Restart();
                using (var fs = new FileStream(testFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess | FileOptions.Asynchronous))
                {
                    for (int i = 0; i < randomWritesCount; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        long offset = (long)(rand.NextDouble() * (seqWriteTotal - 4096));
                        int bytesRead;
                        try
                        {
                            fs.Seek(offset, SeekOrigin.Begin);
                            bytesRead = await fs.ReadAsync(randomBuffer.AsMemory(0, randomBuffer.Length), token);
                        }
                        catch (IOException ioEx)
                        {
                            throw new IOException($"Random 4K read failed at offset {offset}. Detail: {ioEx.Message}", ioEx);
                        }

                        if (bytesRead != randomBuffer.Length)
                        {
                            throw new IOException($"Random 4K read returned only {bytesRead} bytes at offset {offset} — file may be corrupted or truncated.");
                        }

                        double elapsedSec = stopwatch.Elapsed.TotalSeconds;
                        RanReadSpeed = Math.Round(elapsedSec > 0 ? ((i + 1) * 4096 / 1024.0 / 1024.0) / elapsedSec : 0, 2);
                        OverallProgress = 75 + (int)((i / (double)randomWritesCount) * 25);

                        if (i % 25 == 0) await Task.Delay(20, token);
                    }
                }
                stopwatch.Stop();
                RanReadSpeed = Math.Round((totalRanWriteBytes / 1024.0 / 1024.0) / stopwatch.Elapsed.TotalSeconds, 2);

                TestStatusText = "Benchmark Completed Successfully.";
                
                // Record history
                History.Insert(0, new BenchmarkResult
                {
                    DateText = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    DiskModel = SelectedDisk.Model,
                    SeqRead = $"{SeqReadSpeed:N1} MB/s",
                    SeqWrite = $"{SeqWriteSpeed:N1} MB/s",
                    RanRead = $"{RanReadSpeed:N2} MB/s",
                    RanWrite = $"{RanWriteSpeed:N2} MB/s"
                });

                _auditLogService.Append("INFO", "BENCHMARK", "0x7001",
                    $"Benchmark completed on disk {SelectedDisk.Index} ({SelectedDisk.Model}) at {driveLetter}:. SeqRead={SeqReadSpeed:N1} MB/s, SeqWrite={SeqWriteSpeed:N1} MB/s, RanRead={RanReadSpeed:N2} MB/s, RanWrite={RanWriteSpeed:N2} MB/s.");
            }
            catch (OperationCanceledException)
            {
                TestStatusText = "Benchmark Aborted.";
                OverallProgress = 0;
                SeqReadSpeed = 0;
                SeqWriteSpeed = 0;
                RanReadSpeed = 0;
                RanWriteSpeed = 0;
                _auditLogService.Append("WARNING", "BENCHMARK", "0x7003",
                    $"Benchmark canceled on disk {SelectedDisk.Index} ({SelectedDisk.Model}).");
            }
            catch (Exception ex)
            {
                TestStatusText = $"Error: {ex.Message}";
                _auditLogService.Append("ERROR", "BENCHMARK", "0x7004",
                    $"Benchmark failed on disk {SelectedDisk.Index} ({SelectedDisk.Model}). Error={ex.Message}");
            }
            finally
            {
                // Force file removal safeguard
                try
                {
                    if (File.Exists(testFilePath))
                    {
                        File.Delete(testFilePath);
                    }
                }
                catch {}

                IsTesting = false;
                _cts = null;
            }
        }

        private static bool TryCreateBenchmarkTarget(DiskInfo disk, out string driveLetter, out string testFilePath, out string error)
        {
            driveLetter = string.Empty;
            testFilePath = string.Empty;
            error = string.Empty;

            if (!disk.IsRealDevice)
            {
                error = "Benchmark requires a real detected disk.";
                return false;
            }

            foreach (var partition in disk.Partitions)
            {
                string candidate = NormalizeDriveLetter(partition.Name);
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                string rootPath = $"{candidate}:\\";
                if (!Directory.Exists(rootPath))
                {
                    continue;
                }

                string benchmarkDirectory = Path.Combine(rootPath, "DiskGuardianBenchmark");
                string probePath = Path.Combine(benchmarkDirectory, $".probe_{Guid.NewGuid():N}.tmp");

                try
                {
                    Directory.CreateDirectory(benchmarkDirectory);
                    File.WriteAllBytes(probePath, Array.Empty<byte>());
                    File.Delete(probePath);

                    driveLetter = candidate;
                    testFilePath = Path.Combine(benchmarkDirectory, $"dg_benchmark_{Guid.NewGuid():N}.dat");
                    return true;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
                {
                    try
                    {
                        if (File.Exists(probePath))
                        {
                            File.Delete(probePath);
                        }
                    }
                    catch
                    {
                    }
                }
            }

            error = "Benchmark requires a writable mounted volume on the selected disk.";
            return false;
        }

        private static string NormalizeDriveLetter(string partitionName)
        {
            if (string.IsNullOrWhiteSpace(partitionName))
            {
                return string.Empty;
            }

            int colonIndex = partitionName.IndexOf(':', StringComparison.Ordinal);
            if (colonIndex <= 0)
            {
                return string.Empty;
            }

            char letter = char.ToUpperInvariant(partitionName[colonIndex - 1]);
            return letter is >= 'A' and <= 'Z' ? letter.ToString() : string.Empty;
        }

        private void CancelBenchmark()
        {
            _cts?.Cancel();
        }
    }
}
