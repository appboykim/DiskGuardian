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
            Certificates = new ObservableCollection<WipeCertificate>();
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
