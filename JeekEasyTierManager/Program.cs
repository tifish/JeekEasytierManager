using System;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using JeekTools;
using JeekTools.Update;

namespace JeekEasyTierManager;

class Program
{
    // Property to track if the application should start hidden
    public static bool StartHidden { get; private set; } = false;

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static int Main(string[] args)
    {
        if (
            SelfUpdateApplier.TryHandleApplyUpdate(
                args,
                out var applyExitCode,
                isPayloadFile: AutoUpdate.IsUpdatePayloadFile,
                targetExeName: "JeekEasyTierManager.exe"
            )
        )
            return applyExitCode;

        var singleInstanceName =
#if DEBUG
            $"JeekEasyTierManager_{McpPipeNames.InstanceId(AppContext.BaseDirectory)}";
#else
            "JeekEasyTierManager";
#endif
        using var singleInstance = new SingleInstance(singleInstanceName);
        if (singleInstance.IsRunning)
        {
            if (!(args.Length > 0 && args[0] == "/hide"))
                singleInstance.SendMessage("SHOW");
            return 0;
        }

        AutoUpdate.CleanUp();

        singleInstance.StartIPCServer(async _ =>
        {
            try
            {
                // Use Avalonia dispatcher to show window on UI thread
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
                {
                    await Dispatcher.UIThread.InvokeAsync(App.ShowMainWindow);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to show window via IPC: {ex.Message}");
            }
        });

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        // Start sync server
        RemoteCall.StartServer("http://0.0.0.0:16666");

        // Check if the application should start hidden
        if (args.Length > 0 && args[0] == "/hide")
        {
            StartHidden = true;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = [Win32RenderingMode.Software],
                CompositionMode = [Win32CompositionMode.RedirectionSurface],
            })
            .With(new FontManagerOptions
            {
                DefaultFamilyName = "Microsoft YaHei UI",
                FontFallbacks =
                [
                    new FontFallback { FontFamily = new FontFamily("Microsoft YaHei") },
                    new FontFallback { FontFamily = new FontFamily("Segoe UI") },
                ],
            })
            .LogToTrace();
}
