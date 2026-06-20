using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DiskGuardian.Services
{
    public class WinpeService
    {
        private readonly string _workspacePath;
        private readonly string _mountPath;
        private readonly string _wimCopyPath;

        public WinpeService()
        {
            // Set temporary workspace inside DiskGuardian directory
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _workspacePath = Path.Combine(baseDir, "scratch", "winpe");
            _mountPath = Path.Combine(_workspacePath, "mount");
            _wimCopyPath = Path.Combine(_workspacePath, "winpe.wim");
        }

        public async Task<bool> BuildWinpeAsync(
            string sourceWimPath,
            string outputTarget,
            bool isUsb,
            bool injectDrivers,
            bool autoStart,
            bool enableNetwork,
            IProgress<int> progress,
            Action<string> logCallback,
            CancellationToken token)
        {
            try
            {
                logCallback("Initializing WinPE actual build environment...");
                progress.Report(5);

                // 1. Clean workspace
                if (Directory.Exists(_workspacePath))
                {
                    logCallback("Cleaning up previous workspace directory...");
                    try
                    {
                        // Clean up mount directory in case it wasn't unmounted properly
                        await RunCommandAsync("dism.exe", $"/Unmount-Image /MountDir:\"{_mountPath}\" /Discard", token);
                        Directory.Delete(_workspacePath, true);
                    }
                    catch (Exception)
                    {
                        // Ignore cleanup errors of missing folders
                    }
                }

                Directory.CreateDirectory(_workspacePath);
                Directory.CreateDirectory(_mountPath);
                token.ThrowIfCancellationRequested();

                // 2. Locate and copy source WIM
                logCallback($"Locating source WIM image: {sourceWimPath}");
                if (!File.Exists(sourceWimPath))
                {
                    logCallback($"[Error] WIM source file not found at: {sourceWimPath}");
                    return false;
                }

                logCallback("Copying base WIM image to workspace...");
                progress.Report(15);
                using (FileStream sourceStream = File.OpenRead(sourceWimPath))
                using (FileStream destStream = File.Create(_wimCopyPath))
                {
                    await sourceStream.CopyToAsync(destStream, 81920, token);
                }
                logCallback("Base WIM copied successfully.");

                // 3. Verify WIM index before mounting
                logCallback("Verifying WIM image index availability...");
                progress.Report(28);
                var wimInfoResult = await RunCommandAsync("dism.exe", $"/Get-WimInfo /WimFile:\"{_wimCopyPath}\"", token);
                logCallback(wimInfoResult.Output);
                if (wimInfoResult.ExitCode != 0 || !wimInfoResult.Output.Contains("Index : 1"))
                {
                    logCallback("[Error] Source WIM does not contain a bootable image at Index 1. Please select a valid Windows PE or Windows installation WIM.");
                    return false;
                }

                // 4. Mount WIM Image
                logCallback("Mounting WIM image to temporary directory (this may take up to a minute)...");
                progress.Report(30);
                string dismMountArgs = $"/Mount-Image /ImageFile:\"{_wimCopyPath}\" /Index:1 /MountDir:\"{_mountPath}\"";
                var mountResult = await RunCommandAsync("dism.exe", dismMountArgs, token);
                logCallback(mountResult.Output);
                if (mountResult.ExitCode != 0)
                {
                    logCallback("[Error] Failed to mount WIM image using DISM.");
                    // Attempt cleanup of potentially stuck mount
                    await RunCommandAsync("dism.exe", $"/Unmount-Image /MountDir:\"{_mountPath}\" /Discard", CancellationToken.None);
                    return false;
                }
                logCallback("WIM image mounted successfully.");

                // 4. Inject DiskGuardian Pro application
                logCallback("Integrating DiskGuardian Pro binaries...");
                progress.Report(50);
                string sys32Path = Path.Combine(_mountPath, "Windows", "System32");
                string currentExePath = Process.GetCurrentProcess().MainModule?.FileName;
                
                if (currentExePath != null && File.Exists(currentExePath))
                {
                    string appTargetName = "DiskGuardian.exe";
                    string appTargetPath = Path.Combine(sys32Path, appTargetName);
                    File.Copy(currentExePath, appTargetPath, true);
                    logCallback($"Copied application executable to: {appTargetPath}");

                    // Copy dependencies if they exist
                    string currentDir = Path.GetDirectoryName(currentExePath);
                    if (currentDir != null)
                    {
                        foreach (string dllFile in Directory.GetFiles(currentDir, "*.dll"))
                        {
                            string destDll = Path.Combine(sys32Path, Path.GetFileName(dllFile));
                            File.Copy(dllFile, destDll, true);
                        }
                    }

                    if (autoStart)
                    {
                        logCallback("Configuring winpeshl.ini for automatic launch on boot...");
                        string iniPath = Path.Combine(sys32Path, "winpeshl.ini");
                        string iniContent = $"[LaunchApp]\nAppPath = %SYSTEMROOT%\\System32\\{appTargetName}\n";
                        await File.WriteAllTextAsync(iniPath, iniContent, Encoding.ASCII, token);
                    }
                }
                else
                {
                    logCallback("[Warning] Failed to locate current executable path. Skipping binary injection.");
                }

                // 5. Inject Drivers if requested
                if (injectDrivers)
                {
                    logCallback("Exporting host storage and NVMe drivers for PE integration...");
                    progress.Report(60);
                    string extDriverPath = Path.Combine(_workspacePath, "host_drivers");
                    try
                    {
                        if (Directory.Exists(extDriverPath)) Directory.Delete(extDriverPath, true);
                        Directory.CreateDirectory(extDriverPath);

                        var exportResult = await RunCommandAsync("dism.exe", $"/Online /Export-Driver /Destination:\"{extDriverPath}\"", token);
                        logCallback(exportResult.Output);

                        logCallback("Injecting exported host drivers into WinPE WIM image...");
                        progress.Report(68);
                        string injectArgs = $"/Image:\"{_mountPath}\" /Add-Driver /Driver:\"{extDriverPath}\" /Recurse /ForceUnsigned";
                        var injectResult = await RunCommandAsync("dism.exe", injectArgs, token);
                        logCallback(injectResult.Output);
                    }
                    catch (Exception ex)
                    {
                        logCallback($"[Warning] Failed to export or inject system drivers: {ex.Message}. Skipping driver injection.");
                    }
                }

                // 6. Network support
                if (enableNetwork)
                {
                    logCallback("Configuring network stack startup settings inside WinPE image...");
                    progress.Report(75);
                    try
                    {
                        string startnetPath = Path.Combine(sys32Path, "startnet.cmd");
                        if (File.Exists(startnetPath))
                        {
                            string originalCmd = await File.ReadAllTextAsync(startnetPath, token);
                            if (!originalCmd.Contains("net start dot3svc"))
                            {
                                string updatedCmd = originalCmd.TrimEnd() + "\r\n" +
                                                   "wpeinit\r\n" +
                                                   "net start dot3svc\r\n" + // Wired LAN (Dot3)
                                                   "net start WlanSvc\r\n";   // Wireless LAN (WlanSvc)
                                await File.WriteAllTextAsync(startnetPath, updatedCmd, token);
                                logCallback("Network stack services added to startnet.cmd successfully.");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logCallback($"[Warning] Failed to write network configuration: {ex.Message}.");
                    }
                }

                string targetLetter = string.Empty;
                if (isUsb)
                {
                    targetLetter = ExtractDriveLetter(outputTarget);
                    if (string.IsNullOrEmpty(targetLetter) || targetLetter.Equals("C", StringComparison.OrdinalIgnoreCase))
                    {
                        logCallback($"[Error] Dangerous write operation blocked on drive: '{targetLetter}:'");
                        return false;
                    }

                    logCallback($"Preparing USB Drive {targetLetter}: partition layout...");
                    progress.Report(80);

                    // 7. Format USB drive safely using diskpart
                    string diskpartScript = Path.Combine(_workspacePath, "diskpart.txt");
                    string dpContent = $"select volume {targetLetter}\nformat fs=fat32 quick label=\"DG_RECOVERY\"\nactive\n";
                    await File.WriteAllTextAsync(diskpartScript, dpContent, token);

                    logCallback("Executing diskpart configuration on target USB device...");
                    string diskpartPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "diskpart.exe");
                    if (!File.Exists(diskpartPath)) diskpartPath = "diskpart.exe";

                    var dpResult = await RunCommandAsync(diskpartPath, $"/s \"{diskpartScript}\"", token);
                    logCallback(dpResult.Output);
                    if (dpResult.ExitCode != 0)
                    {
                        logCallback("[Warning] diskpart reported non-zero code. Attempting to proceed anyway...");
                    }

                    // 8. Inject bootloader configurations using bcdboot
                    logCallback($"Injecting bootloader configurations onto USB drive {targetLetter}:...");
                    string bcdbootPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "bcdboot.exe");
                    if (!File.Exists(bcdbootPath)) bcdbootPath = "bcdboot.exe";

                    string bcdbootArgs = $"\"{Path.Combine(_mountPath, "Windows")}\" /s {targetLetter}: /f ALL";
                    var bcdResult = await RunCommandAsync(bcdbootPath, bcdbootArgs, token);
                    logCallback(bcdResult.Output);
                    if (bcdResult.ExitCode != 0)
                    {
                        logCallback("[Error] Failed to install bootloader files via bcdboot.");
                        return false;
                    }
                }

                // 9. Unmount WIM Image and Commit
                logCallback("Unmounting WIM image and committing changes (saving image)...");
                progress.Report(88);
                string dismUnmountArgs = $"/Unmount-Image /MountDir:\"{_mountPath}\" /Commit";
                var unmountResult = await RunCommandAsync("dism.exe", dismUnmountArgs, token);
                logCallback(unmountResult.Output);
                if (unmountResult.ExitCode != 0)
                {
                    logCallback("[Error] Failed to unmount and commit WIM image.");
                    return false;
                }
                logCallback("WIM image committed successfully.");

                // 10. Finalizing Output (USB vs ISO)
                if (isUsb)
                {
                    logCallback("Deploying committed boot WIM image to USB sources...");
                    progress.Report(95);

                    string usbSourcesDir = Path.Combine($"{targetLetter}:\\", "sources");
                    Directory.CreateDirectory(usbSourcesDir);

                    string usbWimDest = Path.Combine(usbSourcesDir, "boot.wim");
                    logCallback($"Copying built PE WIM to USB boot payload: {usbWimDest}");

                    using (FileStream sourceStream = File.OpenRead(_wimCopyPath))
                    using (FileStream destStream = File.Create(usbWimDest))
                    {
                        await sourceStream.CopyToAsync(destStream, 81920, token);
                    }
                    logCallback("USB Boot Recovery Media is fully written and deployed!");
                }
                else
                {
                    logCallback($"Compiling bootable ISO container image at: {outputTarget}");
                    progress.Report(95);

                    string oscdimgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), 
                        "Windows Kits", "10", "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "oscdimg.exe");

                    if (File.Exists(oscdimgPath))
                    {
                        logCallback("Running oscdimg.exe deployment tools to compile bootable ISO...");
                        string etfsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                            "Windows Kits", "10", "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "etfsboot.com");
                        
                        if (!File.Exists(etfsPath))
                        {
                            etfsPath = Path.Combine(_workspacePath, "etfsboot.com");
                        }

                        string isoArgs = $"-n -m -b\"{etfsPath}\" \"{_workspacePath}\" \"{outputTarget}\"";
                        var isoResult = await RunCommandAsync(oscdimgPath, isoArgs, token);
                        logCallback(isoResult.Output);
                        if (isoResult.ExitCode != 0)
                        {
                            logCallback("[Error] oscdimg.exe execution failed.");
                            return false;
                        }
                    }
                    else
                    {
                        logCallback("[Error] oscdimg.exe not found! Windows Assessment and Deployment Kit (ADK) Deployment Tools must be installed to compile ISO images.");
                        return false;
                    }
                }

                progress.Report(100);
                logCallback("Verification checks passed. Recovery media is successfully compiled!");
                return true;
            }
            catch (OperationCanceledException)
            {
                logCallback("WinPE Build process was canceled by user request.");
                // Cleanup mount point on cancellation
                await RunCommandAsync("dism.exe", $"/Unmount-Image /MountDir:\"{_mountPath}\" /Discard", CancellationToken.None);
                return false;
            }
            catch (Exception ex)
            {
                logCallback($"[Error] Fatal failure occurred during build: {ex.Message}");
                return false;
            }
        }

        private static string ExtractDriveLetter(string target)
        {
            if (string.IsNullOrEmpty(target)) return string.Empty;

            // Match patterns like "SanDisk (E:)" or "USB Drive E:" or bare "E:"
            var match = Regex.Match(target, @"\b([A-Za-z]):\b");
            if (match.Success)
            {
                return match.Groups[1].Value.ToUpperInvariant();
            }

            return string.Empty;
        }

        private struct CommandResult
        {
            public int ExitCode;
            public string Output;
        }

        private async Task<CommandResult> RunCommandAsync(string command, string arguments, CancellationToken token)
        {
            var tcs = new TaskCompletionSource<CommandResult>();
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = arguments,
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

                using (token.Register(() => { try { process.Kill(); } catch { } }))
                {
                    await process.WaitForExitAsync(token);
                    tcs.SetResult(new CommandResult
                    {
                        ExitCode = process.ExitCode,
                        Output = outputBuilder.ToString()
                    });
                }
            }
            catch (Exception ex)
            {
                tcs.SetResult(new CommandResult
                {
                    ExitCode = -1,
                    Output = $"Exception running command: {ex.Message}\n{outputBuilder}"
                });
            }
            finally
            {
                process.Dispose();
            }

            return await tcs.Task;
        }
    }
}
