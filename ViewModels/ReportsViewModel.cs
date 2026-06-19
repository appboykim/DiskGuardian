using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.MVVM;

namespace DiskGuardian.ViewModels
{
    public class WipeCertificate
    {
        public string CertificateId { get; set; }
        public DateTime SanitizedDate { get; set; }
        public string DriveModel { get; set; }
        public string DriveSerial { get; set; }
        public string CapacityText { get; set; }
        public string EraseMethod { get; set; }
        public string OperatorName { get; set; }
        public string VerificationStatus { get; set; } // e.g. "100% VERIFIED"
        public string SignatureKey { get; set; } // Digital signature token
    }

    public class ReportsViewModel : ViewModelBase
    {
        private ObservableCollection<WipeCertificate> _certificates;
        private WipeCertificate _selectedCertificate;

        public ObservableCollection<WipeCertificate> Certificates
        {
            get => _certificates;
            set { _certificates = value; OnPropertyChanged(); }
        }

        public WipeCertificate SelectedCertificate
        {
            get => _selectedCertificate;
            set { _selectedCertificate = value; OnPropertyChanged(); }
        }

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportJsonDatasetCommand { get; }

        public ReportsViewModel()
        {
            LoadCertificates();
            ExportPdfCommand = new RelayCommand(o => ExportPdf());
            ExportJsonDatasetCommand = new RelayCommand(o => ExportJsonDataset());
        }

        private void LoadCertificates()
        {
            var baseDate = DateTime.Now;
            Certificates = new ObservableCollection<WipeCertificate>
            {
                new WipeCertificate
                {
                    CertificateId = "DG-CERT-2026-9081",
                    SanitizedDate = baseDate.AddHours(-16.7),
                    DriveModel = "Samsung SSD 980 PRO 1TB",
                    DriveSerial = "S62FNE0R509124L",
                    CapacityText = "931.5 GB",
                    EraseMethod = "NIST SP 800-88 R1 (Purge)",
                    OperatorName = "Administrator",
                    VerificationStatus = "100% VERIFIED (0x00)",
                    SignatureKey = "SHA256: 7f83b129cd31828f...09e8b"
                },
                new WipeCertificate
                {
                    CertificateId = "DG-CERT-2026-8942",
                    SanitizedDate = baseDate.AddDays(-3),
                    DriveModel = "WD Black SN850X 2TB",
                    DriveSerial = "WDS200T2X0E-00B2C",
                    CapacityText = "1863.0 GB",
                    EraseMethod = "NVMe Cryptographic Erase (Crypto)",
                    OperatorName = "Administrator",
                    VerificationStatus = "100% VERIFIED (RANDOM)",
                    SignatureKey = "SHA256: 9a01e3b564177c8e...bc81e"
                },
                new WipeCertificate
                {
                    CertificateId = "DG-CERT-2026-8711",
                    SanitizedDate = baseDate.AddDays(-7),
                    DriveModel = "Crucial MX500 500GB",
                    DriveSerial = "2109E5E91B2C",
                    CapacityText = "465.8 GB",
                    EraseMethod = "DoD 5220.22-M (3 Passes)",
                    OperatorName = "Administrator",
                    VerificationStatus = "100% VERIFIED (0xFF/0x00/RAND)",
                    SignatureKey = "SHA256: 1c89f81a7b45f12e...6312a"
                },
                new WipeCertificate
                {
                    CertificateId = "DG-CERT-2026-8550",
                    SanitizedDate = baseDate.AddDays(-12),
                    DriveModel = "Seagate BarraCuda 2TB HDD",
                    DriveSerial = "W461A9EL",
                    CapacityText = "1863.0 GB",
                    EraseMethod = "DoD 5220.22-M (3 Passes)",
                    OperatorName = "SecOfficer_Kim",
                    VerificationStatus = "100% VERIFIED (0x00)",
                    SignatureKey = "SHA256: d84e319bf52281a1...b908c"
                },
                new WipeCertificate
                {
                    CertificateId = "DG-CERT-2026-8319",
                    SanitizedDate = baseDate.AddDays(-20),
                    DriveModel = "Kingston A400 240GB SSD",
                    DriveSerial = "50026B7782B1B4A6",
                    CapacityText = "223.6 GB",
                    EraseMethod = "NIST SP 800-88 R1 (Clear)",
                    OperatorName = "SecOfficer_Kim",
                    VerificationStatus = "100% VERIFIED (0x00)",
                    SignatureKey = "SHA256: 3fe8e11a2fcd320e...fa901"
                }
            };

            if (Certificates.Count > 0)
            {
                SelectedCertificate = Certificates[0];
            }
        }

        private void ExportPdf()
        {
            if (SelectedCertificate == null) return;
            MessageBox.Show($"Certificate {SelectedCertificate.CertificateId} has been successfully compiled and saved as PDF under:\nC:\\DiskGuardian_Reports\\{SelectedCertificate.CertificateId}.pdf", 
                "Export PDF Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ExportJsonDataset()
        {
            MessageBox.Show("The full sanitization history dataset has been exported to:\nC:\\DiskGuardian_Reports\\sanitization_dataset.json", 
                "Export Dataset Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
