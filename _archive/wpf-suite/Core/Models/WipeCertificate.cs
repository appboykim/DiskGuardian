using System;

namespace DiskGuardian.Core.Models
{
    public class WipeCertificate
    {
        public string CertificateId { get; set; } = string.Empty;
        public DateTime SanitizedDate { get; set; }
        public string DriveModel { get; set; } = string.Empty;
        public string DriveSerial { get; set; } = string.Empty;
        public string CapacityText { get; set; } = string.Empty;
        public string EraseMethod { get; set; } = string.Empty;
        public string OperatorName { get; set; } = string.Empty;
        public string VerificationStatus { get; set; } = string.Empty;
        public string SignatureKey { get; set; } = string.Empty;
        public int DiskIndex { get; set; }
        public string DeviceId { get; set; } = string.Empty;
    }
}
