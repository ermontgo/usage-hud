using System.Runtime.InteropServices;
using Hud.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Hud.Windows;

public partial class App : Application
{
    private readonly DispatcherQueue _queue;
    private SettingsWindow? _settings;
    private WidgetProvider? _widgets;
    private DispatcherQueueTimer? _timer;

    public App()
    {
        InitializeComponent();
        _queue = DispatcherQueue.GetForCurrentThread();
        UnhandledException += (_, args) =>
        {
            StartupLog.Write(args.Exception.ToString());
            args.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ShowSettings();
    }

    public void ShowSettings()
    {
        _queue.TryEnqueue(ShowSettingsOnUi);
    }

    private void ShowSettingsOnUi()
    {
        var window = EnsureWindow();
        window.Activate();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        _ = Native.ShowWindow(hwnd, 9);
        _ = Native.SetForegroundWindow(hwnd);
        EnsureWidgets(window);
    }

    private SettingsWindow EnsureWindow()
    {
        if (_settings is not null)
        {
            return _settings;
        }

        var session = AppHost.EnsureSession();
        _settings = new SettingsWindow(session);
        AppHost.ShowSettings = ShowSettings;
        return _settings;
    }

    private void EnsureWidgets(SettingsWindow window)
    {
        if (_timer is not null)
        {
            return;
        }

        try
        {
            _widgets = new WidgetProvider();
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
        }

        _timer = window.DispatcherQueue.CreateTimer();
        _timer.Interval = PollSchedule.AgentsActive;
        _timer.Tick += (_, _) => PushWidgets();
        _timer.Start();
        PushWidgets();
    }

    private void PushWidgets()
    {
        try
        {
            _widgets?.PushAll();
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
        }
    }

    private static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
    }
}

public static class AppHost
{
    public static HudSession? Session { get; set; }
    public static Action? ShowSettings { get; set; }

    public static HudSession EnsureSession()
    {
        if (Session is not null)
        {
            return Session;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var session = new HudSession(
            new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
            new PasswordVaultSecretStore(),
            new PhysicalTextFiles(),
            new SystemCommandRunner(),
            home,
            Environment.GetEnvironmentVariable("USAGEHUD_GITHUB_CLIENT_ID"),
            Environment.GetEnvironmentVariable("USAGEHUD_GITHUB_CLIENT_SECRET"));
        session.Start();
        Session = session;
        return session;
    }
}
