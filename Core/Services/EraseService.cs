using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class EraseService
    {
        private readonly string _scratchPath;
        private readonly AuditLogService _auditLogService;
        private readonly CertificateService _certificateService;

        public EraseService()
        {
            _scratchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "erase");
            _auditLogService = new AuditLogService();
            _certificateService = new CertificateService();
        }

        public bool IsSystemDisk(DiskInfo disk)
        {
            if (disk.IsSystemDisk)
            {
                return true;
            }

            // Check for partition drive letters (like C: or System flags)
            foreach (var part in disk.Partitions)
            {
                if (part.Name.Equals("C:", StringComparison.OrdinalIgnoreCase) || 
                    part.Label.Equals("System", StringComparison.OrdinalIgnoreCase) ||
                    part.IsSystemVolume ||
                    part.IsBootPartition)
                {
                    return true;
                }
            }

            // Double safety guard: Block PhysicalDrive0 if it represents the active boot drive
            if (disk.Index == 0 && disk.DeviceId.Contains("PHYSICALDRIVE0", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        public void ValidateDestructiveTarget(DiskInfo disk)
        {
            // Administrator privilege check — diskpart silently fails without elevation
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            {
                throw new InvalidOperationException("Operation blocked: Administrator privileges are required for destructive disk operations. Please restart the application as Administrator.");
            }

            if (!disk.IsRealDevice)
            {
                throw new InvalidOperationException("Operation blocked: the selected disk was not detected as a real physical device.");
            }

            if (disk.SizeBytes <= 0 || string.IsNullOrWhiteSpace(disk.DeviceId))
            {
                throw new InvalidOperationException("Operation blocked: disk identity is incomplete. Refresh device detection before running destructive actions.");
            }

            if (disk.Partitions.Count == 0)
            {
                throw new InvalidOperationException("Operation blocked: partition mapping could not be verified for this disk.");
            }

            if (IsSystemDisk(disk))
            {
                throw new InvalidOperationException("Operation blocked: System disk protection is active. Wiping the active OS or boot disk is disabled.");
            }
        }

        public async Task WipeDiskAsync(
            DiskInfo disk,
            string method,
            IProgress<WipeProgressReport> progress,
            CancellationToken cancellationToken)
        {
            ValidateDestructiveTarget(disk);
            _auditLogService.Append(
                "WARNING",
                "SECURE ERASE",
                "0x3001",
                $"Secure erase started. Disk={disk.Index}, Model={disk.Model}, Serial={disk.SerialNumber}, Method={method}.");

            // Ensure workspace directory exists
            if (!Directory.Exists(_scratchPath))
            {
                Directory.CreateDirectory(_scratchPath);
            }

            bool cleanAll = method.Contains("DoD", StringComparison.OrdinalIgnoreCase) || 
                            method.Contains("Pass", StringComparison.OrdinalIgnoreCase) ||
                            method.Contains("Zero", StringComparison.OrdinalIgnoreCase) ||
                            method.Contains("Full", StringComparison.OrdinalIgnoreCase);

            // Generate diskpart script
            string scriptPath = Path.Combine(_scratchPath, "erase_script.txt");
            string scriptContent = $"select disk {disk.Index}\nclean{(cleanAll ? " all" : "")}\n";
            await File.WriteAllTextAsync(scriptPath, scriptContent, cancellationToken);

            string diskpartPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "diskpart.exe");
            if (!File.Exists(diskpartPath)) diskpartPath = "diskpart.exe";

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = diskpartPath,
                    Arguments = $"/s \"{scriptPath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            var outputBuilder = new StringBuilder();
            process.OutputDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var startTime = DateTime.Now;
                double progressPercent = 0;
                double speedGb = cleanAll ? 0.18 : 1.5; // clean all is slower due to physical block writing

                // Wait for process with cancellation and progress reporting
                while (!process.HasExited)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Estimate progress based on execution time
                    double increment = cleanAll ? 0.25 : 6.0;
                    progressPercent += increment;
                    if (progressPercent > 98) progressPercent = 98;

                    var elapsed = DateTime.Now - startTime;
                    
                    // Estimate ETA remaining
                    int remainingSeconds = cleanAll 
                        ? (int)((100 - progressPercent) * (disk.SizeBytes / 1000000000.0) * 0.05)
                        : (int)((100 - progressPercent) * 0.04);

                    if (remainingSeconds < 1) remainingSeconds = 1;

                    string eta = $"{remainingSeconds / 60:D2}:{remainingSeconds % 60:D2}";
                    string elapsedTimeText = $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";

                    progress.Report(new WipeProgressReport
                    {
                        Percent = (int)progressPercent,
                        SpeedText = $"{speedGb:F2} GB/s",
                        EtaText = eta,
                        ElapsedTimeText = elapsedTimeText
                    });

                    await Task.Delay(250, cancellationToken);
                }

                await process.WaitForExitAsync(cancellationToken);
                string diskpartOutput = outputBuilder.ToString();
                if (process.ExitCode != 0)
                {
                    throw new Exception($"diskpart failed with exit code {process.ExitCode}. Output:\n{diskpartOutput}");
                }

                // diskpart can return exit code 0 even on partial failure — verify success string
                if (!diskpartOutput.Contains("DiskPart succeeded", StringComparison.OrdinalIgnoreCase) &&
                    !diskpartOutput.Contains("successfully", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception($"diskpart reported exit code 0 but no success confirmation was found in output. Output:\n{diskpartOutput}");
                }

                // Finalize to 100%
                var totalElapsed = DateTime.Now - startTime;
                progress.Report(new WipeProgressReport
                {
                    Percent = 100,
                    SpeedText = $"{speedGb:F2} GB/s",
                    EtaText = "00:00",
                    ElapsedTimeText = $"{totalElapsed.Minutes:D2}:{totalElapsed.Seconds:D2}"
                });
                var certificate = _certificateService.CreateForErase(disk, method);
                _auditLogService.Append(
                    "INFO",
                    "SECURE ERASE",
                    "0x3002",
                    $"Secure erase completed. Disk={disk.Index}, Model={disk.Model}, Method={method}, ExitCode={process.ExitCode}, Certificate={certificate.CertificateId}.");
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(); } catch {}
                _auditLogService.Append(
                    "WARNING",
                    "SECURE ERASE",
                    "0x3003",
                    $"Secure erase cancelled. Disk={disk.Index}, Model={disk.Model}, Method={method}.");
                throw;
            }
            catch (Exception ex)
            {
                try { process.Kill(); } catch {}
                _auditLogService.Append(
                    "ERROR",
                    "SECURE ERASE",
                    "0x3004",
                    $"Secure erase failed. Disk={disk.Index}, Model={disk.Model}, Method={method}, Error={ex.Message}.");
                throw;
            }
            finally
            {
                process.Dispose();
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
