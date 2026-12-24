using Avalonia.Controls;

namespace BclToolApp.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is not BclToolApp.ViewModels.MainWindowViewModel vm) return;
            try
            {
                await vm.GameDiscovery.DiscoverCommand.ExecuteAsync(null);
            }
            catch (System.Exception ex)
            {
                vm.GameDiscovery.Status = $"초기 검색 실패: {ex.Message}";
            }
        };
    }
}
