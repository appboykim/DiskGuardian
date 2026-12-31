namespace DiskGuardian.Core.Models
{
    public class GlobalSettings
    {
        public bool ProtectSystemDisk { get; set; } = true;
        public bool RequireDoubleConfirmation { get; set; } = true;
        public bool AutoGenerateCertificates { get; set; } = true;
        public bool IsCelsius { get; set; } = true;
        public string SelectedRefreshInterval { get; set; } = "15 Seconds";
        public string SelectedUpdateChannel { get; set; } = "Stable Release";
        public string SelectedLanguage { get; set; } = "English (US)";
    }

    public class UpdateManifest
    {
        public string Channel { get; set; } = "Stable Release";
        public string Version { get; set; } = string.Empty;
        public string ReleaseDate { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }
}
