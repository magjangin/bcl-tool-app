using Avalonia.Controls;

namespace BclToolApp.Views;

public partial class MainWindow : Window
{
    private bool _isClosed;

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (_isClosed || DataContext is not BclToolApp.ViewModels.MainWindowViewModel vm) return;
            try
            {
                await vm.GameDiscovery.DiscoverCommand.ExecuteAsync(null);
            }
            catch (System.Exception ex)
            {
                if (!_isClosed)
                    vm.GameDiscovery.Status = $"초기 검색 실패: {ex.Message}";
            }
        };
        Closed += (_, _) =>
        {
            _isClosed = true;
            if (DataContext is not BclToolApp.ViewModels.MainWindowViewModel vm) return;
            vm.GameDiscovery.CancelPendingWork();
            if (vm.AssemblyDiff.FindDonorCancelCommand.CanExecute(null))
                vm.AssemblyDiff.FindDonorCancelCommand.Execute(null);
        };
    }
}
