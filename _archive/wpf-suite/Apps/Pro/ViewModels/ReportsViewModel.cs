using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using DiskGuardian.Core.Models;
using DiskGuardian.Core.MVVM;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro.ViewModels
{
    public class ReportsViewModel : ViewModelBase
    {
        private readonly CertificateService _certificateService;
        private ObservableCollection<WipeCertificate> _certificates = new();
        private WipeCertificate? _selectedCertificate;

        public ObservableCollection<WipeCertificate> Certificates
        {
            get => _certificates;
            set { _certificates = value; OnPropertyChanged(); }
        }

        public WipeCertificate? SelectedCertificate
        {
            get => _selectedCertificate;
            set { _selectedCertificate = value; OnPropertyChanged(); }
        }

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportJsonDatasetCommand { get; }

        public ReportsViewModel()
        {
            _certificateService = new CertificateService();
            LoadCertificates();
            ExportPdfCommand = new RelayCommand(_ => ExportCertificate(), _ => SelectedCertificate != null);
            ExportJsonDatasetCommand = new RelayCommand(_ => ExportJsonDataset());
        }

        private void LoadCertificates()
        {
            Certificates = new ObservableCollection<WipeCertificate>(_certificateService.ReadAll());
            SelectedCertificate = Certificates.Count > 0 ? Certificates[0] : null;
            CommandManager.InvalidateRequerySuggested();
        }

        private void ExportCertificate()
        {
            if (SelectedCertificate == null)
            {
                return;
            }

            try
            {
                string path = _certificateService.ExportHtml(SelectedCertificate);
                MessageBox.Show($"Certificate exported successfully:\n{path}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Certificate export failed: {ex.Message}", "Export Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportJsonDataset()
        {
            try
            {
                string path = _certificateService.ExportDataset();
                MessageBox.Show($"Sanitization dataset exported successfully:\n{path}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Dataset export failed: {ex.Message}", "Export Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
