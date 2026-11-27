using Hud.Core;
using Microsoft.UI.Xaml;

namespace Hud.Windows;

public partial class App : Application
{
    private readonly SettingsWindow _settings;
    private readonly WidgetProvider _widgets = new();
    private readonly bool _startHidden;

    public App(bool startHidden)
    {
        _startHidden = startHidden;
        InitializeComponent();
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
        AppHost.Session = session;
        _settings = new SettingsWindow(session);
        AppHost.ShowSettings = () =>
        {
            _settings.DispatcherQueue.TryEnqueue(() =>
            {
                _settings.Activate();
            });
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (!_startHidden)
        {
            _settings.Activate();
        }

        var timer = _settings.DispatcherQueue.CreateTimer();
        timer.Interval = PollSchedule.AgentsActive;
        timer.Tick += (_, _) => PushWidgets();
        timer.Start();
        PushWidgets();
    }

    private void PushWidgets()
    {
        try
        {
            _widgets.PushAll();
        }
        catch (Exception)
        {
            // The Widgets host is not attached in a plain settings launch.
        }
    }
}

public static class AppHost
{
    public static HudSession? Session { get; set; }
    public static Action? ShowSettings { get; set; }
}
