using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Markup.Xaml;
using MinerSearch.Avalonia.ViewModels;
using MinerSearch.Avalonia.Views;

namespace MinerSearch.Avalonia;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = new MainViewModel();
            desktop.MainWindow = new MainWindow { DataContext = vm };
            // Смену темы применяем после создания окна: установка RequestedThemeVariant
            // до создания MainWindow может заблокировать инициализацию FluentTheme.
            RequestedThemeVariant = vm.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
