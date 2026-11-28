using Hud.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;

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
    }

    private void OpenDeveloperSettings(object sender, RoutedEventArgs args)
    {
        _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:developers"));
    }

    private void ShowPinSteps(object sender, RoutedEventArgs args)
    {
        Message.Text = "Install the MSIX, turn Developer Mode on, then press Win+W. Choose the plus beside your picture and add Usage HUD.";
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
        var status = await _session.StatusAsync(CancellationToken.None);
        var snapshot = _session.Current;
        Preview.Text = PreviewText(snapshot);
        CursorStatus.Text = status.CursorSignedIn
            ? "Signed in. The IDE database and web cookies are not read."
            : "Not signed in.";
        if (!string.IsNullOrWhiteSpace(status.CursorLoginError))
        {
            CursorStatus.Text += " " + status.CursorLoginError;
        }

        CopilotStatus.Text = status.CopilotSignedIn ? "Token saved." : "Not signed in.";
        if (!string.IsNullOrWhiteSpace(status.CopilotUserCode))
        {
            CopilotStatus.Text += $" GitHub code {status.CopilotUserCode}.";
        }

        if (!string.IsNullOrWhiteSpace(status.CopilotError))
        {
            CopilotStatus.Text += " " + status.CopilotError;
        }

        ClaudeStatus.Text = status.Claude switch
        {
            "ok" => "Claude Code session found.",
            "expired" => "Claude Code session expired. Open Claude Code.",
            "api-key" => "This login is an API key, so there is no plan window.",
            _ => "Claude Code is not signed in."
        };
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
