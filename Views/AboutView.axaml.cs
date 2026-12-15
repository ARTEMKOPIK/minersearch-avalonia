using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using MinerSearch.Avalonia.Models;
using MinerSearch.Avalonia.ViewModels;

namespace MinerSearch.Avalonia.Views;

public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private async void OnOpenTelegram(object? sender, RoutedEventArgs e) => await OpenUrl("https://t.me/MinerSearch_blog");

    private async void OnOpenGitHub(object? sender, RoutedEventArgs e) => await OpenUrl("https://github.com/BlendLog/MinerSearch");

    private async Task OpenUrl(string url)
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher != null) await launcher.LaunchUriAsync(new Uri(url));
        }
        catch { }
    }

    private async void OnCopyDeviceId(object? sender, RoutedEventArgs e)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null) await clipboard.SetTextAsync(AppData.DeviceId);
        }
        catch { }
        if (DataContext is MainViewModel vm)
            vm.ShowToast($"Device ID скопирован: {AppData.DeviceId}");
    }
}
