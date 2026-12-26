using System;
using System.Runtime;
using Avalonia;
using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Jeek.Avalonia.Localization;

namespace JeekEasyTierManager;

public partial class App : Application
{
    private static MainWindow? _mainWindow;
    private static DispatcherTimer? _memoryTrimTimer;
    private static TrayIcons? _trayIcons;
    private static TrayIcon? _trayIcon;
    private static NativeMenuItem? _showHideMenuItem;
    private static NativeMenuItem? _restartServiceMenuItem;
    private static NativeMenuItem? _stopServiceMenuItem;
    private static NativeMenuItem? _exitMenuItem;

    public static MainWindow? MainWindow => _mainWindow;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Localizer.SetLocalizer(new TabLocalizer());
            // Default to English; the saved language preference is applied after settings load.
            Localizer.Language = "en";

            _mainWindow = new MainWindow();
            desktop.MainWindow = _mainWindow;

            // Initialize tray icon
            InitializeTrayIcon();

            // Set shutdown mode to not exit when all windows are closed
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Unified MCP server (active in both Debug and Release builds).
            DebugMcpServer.Start();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void InitializeTrayIcon()
    {
        using var iconStream = AssetLoader.Open(new Uri("avares://JeekEasyTierManager/App.ico"));
        _trayIcon = new TrayIcon()
        {
            Icon = new WindowIcon(iconStream),
            IsVisible = true,
        };

        // Create right-click menu
        var menu = new NativeMenu();

        // Show/Hide main window
        _showHideMenuItem = new NativeMenuItem();
        _showHideMenuItem.Click += (sender, e) => ToggleMainWindow();
        menu.Add(_showHideMenuItem);

        // Separator
        menu.Add(new NativeMenuItemSeparator());

        // Restart service
        _restartServiceMenuItem = new NativeMenuItem
        {
            Command = MainViewModel.Instance.RestartSelectedServicesCommand,
        };
        menu.Add(_restartServiceMenuItem);

        // Stop service
        _stopServiceMenuItem = new NativeMenuItem
        {
            Command = MainViewModel.Instance.StopSelectedServicesCommand,
        };
        menu.Add(_stopServiceMenuItem);

        // Separator
        menu.Add(new NativeMenuItemSeparator());

        // Exit application
        _exitMenuItem = new NativeMenuItem();
        _exitMenuItem.Click += (sender, e) => ExitApplication();
        menu.Add(_exitMenuItem);

        _trayIcon.Menu = menu;

        _trayIcon.Clicked += (sender, e) =>
        {
            ToggleMainWindow();
        };

        _trayIcons = [_trayIcon];

        UpdateTrayTexts();
        Localizer.LanguageChanged += (sender, e) => UpdateTrayTexts();

        // Attach to Application so Avalonia registers the native Win32 tray icon.
        TrayIcon.SetIcons(this, _trayIcons);
    }

    private static void UpdateTrayTexts()
    {
        if (_trayIcon != null)
        {
            var title = Localizer.Get("Menu_AppTitle");
            _trayIcon.ToolTipText =
                AutoUpdate.LocalCommitCount <= 0 && !string.IsNullOrEmpty(AutoUpdate.BuildTimeText)
                    ? $"{title} ({AutoUpdate.DisplayVersion})"
                    : title;
        }
        if (_showHideMenuItem != null)
            _showHideMenuItem.Header = Localizer.Get("Menu_ShowHide");
        if (_restartServiceMenuItem != null)
            _restartServiceMenuItem.Header = Localizer.Get("Menu_RestartService");
        if (_stopServiceMenuItem != null)
            _stopServiceMenuItem.Header = Localizer.Get("Menu_StopService");
        if (_exitMenuItem != null)
            _exitMenuItem.Header = Localizer.Get("Menu_Exit");
    }

    public static void ShowMainWindow()
    {
        if (_mainWindow == null)
            return;

        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;

        _mainWindow.Show();
        _mainWindow.Activate();
        _mainWindow.BringIntoView();
    }

    public static void ToggleMainWindow()
    {
        if (_mainWindow != null)
        {
            if (_mainWindow.IsVisible)
            {
                _mainWindow.Hide();
                ScheduleMemoryTrim();
            }
            else
            {
                ShowMainWindow();
            }
        }
    }

    public static void ScheduleMemoryTrim()
    {
        if (_memoryTrimTimer is null)
        {
            _memoryTrimTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _memoryTrimTimer.Tick += (_, _) =>
            {
                _memoryTrimTimer.Stop();
                if (_mainWindow is { IsVisible: true })
                    return;

                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            };
        }
        _memoryTrimTimer.Stop();
        _memoryTrimTimer.Start();
    }

    public static void ExitApplication()
    {
        // Hide and detach tray icon, or ghost icons accumulate in the notification area.
        if (_trayIcon != null)
            _trayIcon.IsVisible = false;
        if (Current != null)
            TrayIcon.SetIcons(Current, null);

        _memoryTrimTimer?.Stop();
        DebugMcpServer.Stop();
        RemoteCall.StopServer();

        // Clean up resources
        MainViewModel.Instance.Dispose();

        // Flush buffered logs before the process exits.
        JeekTools.LogManager.Shutdown();

        if (Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }
}
