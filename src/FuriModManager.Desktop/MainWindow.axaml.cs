using Avalonia.Controls;

namespace FuriModManager.Desktop;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is MainWindowViewModel viewModel)
                await viewModel.LoadAsync();
        };
    }
}
