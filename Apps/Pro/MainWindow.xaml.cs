using System.Windows;
using System.ComponentModel;
using System.Windows.Threading;
using DiskGuardian.Core.Services;
using DiskGuardian.Pro.ViewModels;

namespace DiskGuardian.Pro;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        Loaded += (_, _) => ApplyLocalization();
        LocalizationService.Instance.PropertyChanged += OnLocalizationChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "Item[]" || e.PropertyName == nameof(LocalizationService.Language))
        {
            ApplyLocalization();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentView))
        {
            ApplyLocalization();
        }
    }

    private void ApplyLocalization()
    {
        Dispatcher.BeginInvoke(() => LocalizationService.Instance.ApplyTo(this), DispatcherPriority.ContextIdle);
    }
}
