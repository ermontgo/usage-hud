using Hud.Core;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Hud.Windows;

public sealed partial class SettingsWindow : Window
{
    private readonly HudSession _session;

    public SettingsWindow(HudSession session)
    {
        _session = session;
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(520, 560));
        _ = RefreshAsync();
    }

    private async void SignInCursor(object sender, RoutedEventArgs args)
    {
        var start = await _session.StartCursorLoginAsync(CancellationToken.None);
        Message.Text = "Approve the sign-in in the browser. Usage HUD keeps that session in PasswordVault.";
        _ = Windows.System.Launcher.LaunchUriAsync(new Uri(start.Url));
    }

    private async void SaveApiKey(object sender, RoutedEventArgs args)
    {
        await _session.SetCursorApiKeyAsync(ApiKey.Text, CancellationToken.None);
        ApiKey.Text = "";
        Message.Text = "API key saved in PasswordVault.";
        await RefreshAsync();
    }

    private async void SignInGitHub(object sender, RoutedEventArgs args)
    {
        try
        {
            var start = await _session.StartCopilotDeviceAsync(CancellationToken.None);
            Message.Text = $"Enter {start.UserCode} on GitHub.";
            _ = Windows.System.Launcher.LaunchUriAsync(new Uri(start.VerificationUri));
        }
        catch (InvalidOperationException exception)
        {
            Message.Text = exception.Message;
        }
    }

    private async void SaveGitHub(object sender, RoutedEventArgs args)
    {
        await _session.SetGitHubTokenAsync(GitHubToken.Text, CancellationToken.None);
        GitHubToken.Text = "";
        Message.Text = "GitHub token saved in PasswordVault.";
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var status = await _session.StatusAsync(CancellationToken.None);
        CursorStatus.Text = status.CursorSignedIn
            ? "Cursor session is stored in PasswordVault."
            : "Cursor is not signed in. The IDE database and web cookies are not read.";
        var claude = status.Claude switch
        {
            "ok" => "Claude Code session found.",
            "expired" => "Claude Code session expired. Open Claude Code.",
            "api-key" => "Claude is an API key login, so there is no plan window.",
            _ => "Claude Code is not signed in."
        };
        CopilotStatus.Text = (status.CopilotSignedIn ? "Copilot token saved. " : "Copilot is not signed in. ") + claude;
        if (!string.IsNullOrWhiteSpace(status.CursorLoginError))
        {
            Message.Text = status.CursorLoginError;
        }
    }
}
