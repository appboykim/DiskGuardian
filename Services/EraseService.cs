using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DiskGuardian.Models;

namespace DiskGuardian.Services
{
    public class EraseService
    {
        public bool IsSystemDisk(DiskInfo disk)
        {
            // WMI mapping or checking partitions for "C:" system volume
            foreach (var part in disk.Partitions)
            {
                if (part.Name.Equals("C:", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public async Task WipeDiskAsync(DiskInfo disk, string method, IProgress<WipeProgressReport> progress, CancellationToken cancellationToken)
        {
            if (IsSystemDisk(disk))
            {
                throw new InvalidOperationException("Operation blocked: System disk protection is active. Wiping the active OS partition is disabled.");
            }

            var rand = new Random();
            double progressPercent = 0;
            var startTime = DateTime.Now;

            // Simple mock loop that simulates disk write throughput
            while (progressPercent < 100)
            {
                cancellationToken.ThrowIfCancellationRequested();

                progressPercent += 1.0;
                if (progressPercent > 100) progressPercent = 100;

                double speedGb = 1.6 + (rand.NextDouble() * 0.5); // 1.6 ~ 2.1 GB/s
                var elapsed = DateTime.Now - startTime;
                
                int remainingSeconds = (int)((100 - progressPercent) * 0.25);
                string eta = $"{remainingSeconds / 60:D2}:{remainingSeconds % 60:D2}";
                string elapsedTimeText = $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";

                progress.Report(new WipeProgressReport
                {
                    Percent = (int)progressPercent,
                    SpeedText = $"{speedGb:F2} GB/s",
                    EtaText = eta,
                    ElapsedTimeText = elapsedTimeText
                });

                await Task.Delay(100, cancellationToken);
            }
        }
    }

    public class WipeProgressReport
    {
        public int Percent { get; set; }
        public string SpeedText { get; set; } = "0.00 MB/s";
        public string EtaText { get; set; } = "--:--";
        public string ElapsedTimeText { get; set; } = "00:00";
    }
}
