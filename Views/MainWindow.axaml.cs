using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using MinerSearch.Avalonia.ViewModels;

namespace MinerSearch.Avalonia.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is MainViewModel vm)
        {
            vm.CloseModals();
            e.Handled = true;
        }
    }
}
