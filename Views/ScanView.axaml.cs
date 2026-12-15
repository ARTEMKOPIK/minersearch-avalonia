using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using MinerSearch.Avalonia.ViewModels;

namespace MinerSearch.Avalonia.Views;

public partial class ScanView : UserControl
{
    public ScanView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private async void OnBrowseFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        try
        {
            var top = TopLevel.GetTopLevel(this);
            if (top?.StorageProvider.CanPickFolder == true)
            {
                var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = "Выберите папку для проверки",
                    AllowMultiple = false,
                });
                if (folders.Count > 0)
                {
                    var path = folders[0].TryGetLocalPath();
                    if (!string.IsNullOrWhiteSpace(path)) vm.Folder = path;
                }
            }
            else
            {
                vm.ShowToast("Выбор папки недоступен в этой среде", warn: true);
            }
        }
        catch
        {
            vm.ShowToast("Не удалось открыть выбор папки", warn: true);
        }
    }

    private void OnResetStages(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        foreach (var s in vm.StageOptions) s.IsEnabled = false;
        vm.ShowToast("Выбор этапов сброшен");
    }
}
