using System;
using System.Text;
using Avalonia;
using Avalonia.Controls;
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

        using var singleInstance = new SingleInstance("JeekEasyTierManager");
        if (singleInstance.IsRunning)
            return 0;

        AutoUpdate.CleanUp();

        singleInstance.StartIPCServer(async _ =>
        {
            // Use Avalonia dispatcher to show window on UI thread
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    // Ensure the window is shown and brought to front
                    if (App.MainWindow != null)
                    {
                        App.MainWindow.Show();
                        App.MainWindow.Activate();
                        App.MainWindow.BringIntoView();
                    }
                });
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
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
