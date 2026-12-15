using Avalonia;
using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia;

internal static class Program
{
    public static bool StartedAfterUpdate { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            // Helper-режим установщика обновления: без Avalonia, без окна.
            if (UpdateInstaller.IsApplyUpdateInvocation(args))
                return UpdateInstaller.RunApplyUpdate(args);

            // Отложенное обновление, сохранённое с прошлого запуска, применяем до инициализации UI.
            if (UpdateInstaller.TryApplyPendingOnStartup())
                return 0;

            UpdateInstaller.TryCleanupHelperFiles();
            StartedAfterUpdate = args.Any(a => string.Equals(a, "--updated", StringComparison.OrdinalIgnoreCase));
            string[] uiArgs = args.Where(a => !string.Equals(a, "--updated", StringComparison.OrdinalIgnoreCase)).ToArray();
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(uiArgs);
            return 0;
        }
        catch (Exception ex)
        {
            UpdateInstaller.LogError("Fatal: " + ex);
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
