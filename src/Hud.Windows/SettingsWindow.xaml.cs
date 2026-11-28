using System.Diagnostics;
using Hud.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;
using Microsoft.Win32;

namespace Hud.Windows;

public sealed partial class SettingsWindow : Window
{
    private readonly HudSession _session;

    public SettingsWindow(HudSession session)
    {
        _session = session;
        InitializeComponent();
        try
        {
            SystemBackdrop = new MicaBackdrop();
            ExtendsContentIntoTitleBar = true;
            AppWindow.Resize(new global::Windows.Graphics.SizeInt32(520, 640));
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
        }
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2);
        timer.Tick += (_, _) => _ = RefreshAsync();
        timer.Start();
        _ = RefreshAsync();
        _ = RefreshWidgetStatusAsync();
    }

    private void OpenDeveloperSettings(object sender, RoutedEventArgs args)
    {
        _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:developers"));
    }

    private async void ReloadWidgets(object sender, RoutedEventArgs args)
    {
        var stopped = 0;
        foreach (var name in new[] { "Widgets", "WidgetService", "WidgetBoard" })
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    stopped++;
                }
                catch (Exception exception)
                {
                    StartupLog.Write(exception.ToString());
                }
            }
        }

        Message.Text = stopped == 0
            ? "The Widgets board was not running. Press Win+W, then the plus beside your picture."
            : "The Widgets board was closed. Press Win+W, then the plus beside your picture.";
        await RefreshWidgetStatusAsync();
    }

    private async void SignInCursor(object sender, RoutedEventArgs args)
    {
        var start = await _session.StartCursorLoginAsync(CancellationToken.None);
        Message.Text = "Approve the sign-in in the browser. Usage HUD keeps that session in PasswordVault.";
        _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri(start.Url));
    }

    private async void SaveApiKey(object sender, RoutedEventArgs args)
    {
        await _session.SetCursorApiKeyAsync(ApiKey.Password, CancellationToken.None);
        ApiKey.Password = "";
        Message.Text = "API key saved in PasswordVault.";
        await RefreshAsync();
    }

    private async void SignInGitHub(object sender, RoutedEventArgs args)
    {
        try
        {
            var start = await _session.StartCopilotDeviceAsync(CancellationToken.None);
            Message.Text = $"Enter {start.UserCode} on GitHub.";
            _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri(start.VerificationUri));
        }
        catch (InvalidOperationException exception)
        {
            Message.Text = exception.Message;
        }
    }

    private async void SaveGitHub(object sender, RoutedEventArgs args)
    {
        await _session.SetGitHubTokenAsync(GitHubToken.Password, CancellationToken.None);
        GitHubToken.Password = "";
        Message.Text = "GitHub token saved in PasswordVault.";
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var status = await _session.StatusAsync(CancellationToken.None);
            var snapshot = _session.Current;
            var cursor = snapshot.Cursor.Configured
                ? $"Signed in. {snapshot.Cursor.Summary}"
                : "Not signed in.";
            if (!string.IsNullOrWhiteSpace(status.CursorLoginError))
            {
                cursor += " " + status.CursorLoginError;
            }

            var copilot = status.CopilotSignedIn ? "Token saved." : "Not signed in.";
            if (!string.IsNullOrWhiteSpace(status.CopilotUserCode))
            {
                copilot += $" GitHub code {status.CopilotUserCode}.";
            }

            if (!string.IsNullOrWhiteSpace(status.CopilotError))
            {
                copilot += " " + status.CopilotError;
            }

            var claude = status.Claude switch
            {
                "ok" => "Claude Code session found.",
                "expired" => "Claude Code session expired. Open Claude Code.",
                "api-key" => "This login is an API key, so there is no plan window.",
                _ => "Claude Code is not signed in."
            };
            var preview = PreviewText(snapshot);
            DispatcherQueue.TryEnqueue(() =>
            {
                Preview.Text = preview;
                CursorStatus.Text = cursor;
                CopilotStatus.Text = copilot;
                ClaudeStatus.Text = claude;
            });
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
        }
    }

    private Task RefreshWidgetStatusAsync()
    {
        string text;
        try
        {
            text = DescribeWidgetRegistration();
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
            text = exception.Message;
        }

        WidgetStatus.Text = text;
        return Task.CompletedTask;
    }

    private static string DescribeWidgetRegistration()
    {
        string version;
        string root;
        try
        {
            var package = global::Windows.ApplicationModel.Package.Current;
            var id = package.Id.Version;
            version = $"{id.Major}.{id.Minor}.{id.Build}.{id.Revision}";
            root = package.InstalledLocation.Path;
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
            return "Usage HUD is not running as an installed package, so Windows cannot list it as a widget.";
        }

        var manifestPath = Path.Combine(root, "AppxManifest.xml");
        var manifest = File.Exists(manifestPath) ? File.ReadAllText(manifestPath) : "";
        var defined = manifest.Contains("Definition Id=\"UsageHud\"", StringComparison.Ordinal);
        var icon = File.Exists(Path.Combine(root, "ProviderAssets", "Icon.png"));
        var screenshot = File.Exists(Path.Combine(root, "ProviderAssets", "Screenshot.png"));
        var developer = DeveloperMode();
        var verdict = !developer
            ? "Developer Mode is off, so Windows hides this sideloaded widget. Turn it on, click Reload the Widgets board, then press Win+W."
            : !defined
                ? "This install does not contain a widget definition."
                : !icon || !screenshot
                    ? "The widget images are missing from the installed package."
                    : "Developer Mode is on and this install contains the Usage HUD widget. Press Win+W and use the plus beside your picture.";
        var message = $"Installed version {version}. {verdict}";
        StartupLog.Write(message + $" icon={icon} screenshot={screenshot} defined={defined}");
        return message;
    }

    private static bool DeveloperMode()
    {
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            try
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock");
                if (key?.GetValue("AllowDevelopmentWithoutDevLicense") is int value && value != 0)
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // The key is absent when Developer Mode has never been switched on.
            }
        }

        return false;
    }

    private static string PreviewText(Snapshot snapshot)
    {
        var parts = new List<string>();
        if (snapshot.Cursor.Configured)
        {
            parts.Add($"Cursor {snapshot.Cursor.Summary}");
        }

        if (snapshot.Copilot.Configured)
        {
            parts.Add($"Copilot {snapshot.Copilot.Summary}");
        }

        if (snapshot.Claude.Configured)
        {
            parts.Add($"Claude {snapshot.Claude.Summary}");
        }

        if (snapshot.ShowAgents)
        {
            parts.Add(snapshot.RunningCount == 1 ? "1 agent running" : $"{snapshot.RunningCount} agents running");
        }

        return parts.Count == 0 ? "Nothing is set up yet. The widget shows a source after you connect it." : string.Join(" · ", parts);
    }
}
