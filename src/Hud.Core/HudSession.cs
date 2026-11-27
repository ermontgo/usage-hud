using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Hud.Core;

public sealed class HudSession : IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly ISecretStore _secrets;
    private readonly ITextFiles _files;
    private readonly ICommandRunner _commands;
    private readonly Func<DateTimeOffset> _now;
    private readonly string _home;
    private readonly string? _gitHubClientId;
    private readonly string? _gitHubClientSecret;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private Snapshot _snapshot;
    private AgentAttention _attention = AgentAttention.None;
    private DateTimeOffset _usageFetchedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _copilotFetchedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _claudeFetchedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _agentsFetchedAt = DateTimeOffset.MinValue;
    private CursorLoginStart? _login;
    private string? _loginError;
    private DeviceCodeStart? _device;
    private string? _copilotError;
    private CancellationTokenSource? _loop;

    public HudSession(
        HttpClient http,
        ISecretStore secrets,
        ITextFiles files,
        ICommandRunner commands,
        string home,
        string? gitHubClientId = null,
        string? gitHubClientSecret = null,
        Func<DateTimeOffset>? now = null)
    {
        _http = http;
        _secrets = secrets;
        _files = files;
        _commands = commands;
        _home = home;
        _gitHubClientId = gitHubClientId;
        _gitHubClientSecret = gitHubClientSecret;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _snapshot = Snapshot.Empty(_now());
    }

    public Snapshot Current => _snapshot;

    public void Start()
    {
        _loop ??= new CancellationTokenSource();
        _ = Task.Run(() => LoopAsync(_loop.Token));
    }

    public async Task<CursorLoginStart> StartCursorLoginAsync(CancellationToken cancellationToken)
    {
        var start = CursorAuth.Begin(_now());
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _login = start;
            _loginError = null;
        }
        finally
        {
            _gate.Release();
        }

        _ = Task.Run(() => WatchCursorLoginAsync(start));
        return start;
    }

    public async Task SetCursorApiKeyAsync(string? value, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            await _secrets.DeleteAsync(SecretNames.CursorApiKey, cancellationToken);
        }
        else
        {
            await _secrets.SetAsync(SecretNames.CursorApiKey, value.Trim(), cancellationToken);
        }

        await CollectAsync(cancellationToken, force: true);
    }

    public async Task<DeviceCodeStart> StartCopilotDeviceAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_gitHubClientId))
        {
            throw new InvalidOperationException("Set USAGEHUD_GITHUB_CLIENT_ID or paste a GitHub token. A device-code sign-in needs a GitHub OAuth client id.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, CopilotDevice.DeviceUrl)
        {
            Content = new StringContent(CopilotDevice.DeviceBody(_gitHubClientId), Encoding.UTF8, "application/x-www-form-urlencoded")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"GitHub device sign-in failed (HTTP {(int)response.StatusCode}).");
        }

        var start = CopilotDevice.ParseStart(body);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _device = start;
            _copilotError = null;
        }
        finally
        {
            _gate.Release();
        }

        _ = Task.Run(() => WatchCopilotDeviceAsync(start));
        return start;
    }

    public async Task SetGitHubTokenAsync(string? value, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            await _secrets.DeleteAsync(SecretNames.GitHubToken, cancellationToken);
        }
        else
        {
            await _secrets.SetAsync(SecretNames.GitHubToken, value.Trim(), cancellationToken);
        }

        await CollectAsync(cancellationToken, force: true);
    }

    public async Task<AuthStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var cursor = await _secrets.GetAsync(SecretNames.CursorRefresh, cancellationToken);
        var apiKey = await _secrets.GetAsync(SecretNames.CursorApiKey, cancellationToken);
        var github = await _secrets.GetAsync(SecretNames.GitHubToken, cancellationToken);
        var claude = (await ReadClaudeCredentialAsync(cancellationToken)).Kind switch
        {
            ClaudeCredentialKind.Token => "ok",
            ClaudeCredentialKind.Expired => "expired",
            ClaudeCredentialKind.ApiKey => "api-key",
            _ => "missing"
        };

        return new AuthStatus(
            !string.IsNullOrWhiteSpace(cursor),
            !string.IsNullOrWhiteSpace(apiKey),
            !string.IsNullOrWhiteSpace(github),
            claude,
            _login?.Url,
            _loginError,
            _device?.UserCode,
            _device?.VerificationUri,
            _copilotError);
    }

    public async Task CollectAsync(CancellationToken cancellationToken, bool force = false)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = _now();
            var cursor = await ReadCursorAsync(now, force, cancellationToken);
            var copilot = await ReadCopilotAsync(force, cancellationToken);
            var claude = await ReadClaudeAsync(now, force, cancellationToken);
            var agents = await ReadAgentsAsync(now, force, cancellationToken);
            var previous = _snapshot.Agents;
            _attention = AgentAttention.Next(previous, agents.Cards, now, _attention);
            _snapshot = new Snapshot(now, cursor, copilot, claude, agents.Cards, _attention.Visible(now), agents.Configured);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await CollectAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // Keep the last snapshot. The next pass retries.
            }

            try
            {
                var delay = _snapshot.RunningCount > 0 ? PollSchedule.AgentsActive : PollSchedule.AgentsIdle;
                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task<UsageMeter> ReadCursorAsync(DateTimeOffset now, bool force, CancellationToken cancellationToken)
    {
        if (!force && now - _usageFetchedAt < PollSchedule.Usage && _snapshot.Cursor.Freshness == Freshness.Live)
        {
            return _snapshot.Cursor;
        }

        var access = await _secrets.GetAsync(SecretNames.CursorAccess, cancellationToken);
        var refresh = await _secrets.GetAsync(SecretNames.CursorRefresh, cancellationToken);
        if (string.IsNullOrWhiteSpace(refresh))
        {
            return UsageMeter.Unconfigured();
        }

        if (Jwt.NeedsRefresh(access, now) || string.IsNullOrWhiteSpace(access))
        {
            var refreshed = await RefreshCursorAsync(refresh, cancellationToken);
            if (refreshed is null)
            {
                return _snapshot.Cursor.Freshness == Freshness.Live
                    ? _snapshot.Cursor.AsStale()
                    : UsageMeter.Missing("Sign in", _loginError);
            }

            access = refreshed;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, CursorUsage.UsageUrl)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            request.Headers.TryAddWithoutValidation("Connect-Protocol-Version", "1");
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                var retried = await RefreshCursorAsync(refresh, cancellationToken);
                if (retried is null)
                {
                    return UsageMeter.Missing("Sign in", _loginError);
                }

                return await ReadCursorWithTokenAsync(retried, cancellationToken);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Keep(_snapshot.Cursor, $"Cursor returned HTTP {(int)response.StatusCode}.");
            }

            _usageFetchedAt = now;
            return await CursorMeterAsync(access, body, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            return Keep(_snapshot.Cursor, exception.Message);
        }
    }

    private async Task<UsageMeter> ReadCursorWithTokenAsync(string access, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, CursorUsage.UsageUrl)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        request.Headers.TryAddWithoutValidation("Connect-Protocol-Version", "1");
        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Keep(_snapshot.Cursor, $"Cursor returned HTTP {(int)response.StatusCode}.");
        }

        _usageFetchedAt = _now();
        return await CursorMeterAsync(access, body, cancellationToken);
    }

    private async Task<UsageMeter> CursorMeterAsync(string access, string body, CancellationToken cancellationToken)
    {
        UsageMeter meter;
        try
        {
            meter = CursorUsage.Parse(body);
        }
        catch (JsonException)
        {
            meter = UsageMeter.Missing("Unavailable", "Cursor returned an unreadable usage response.");
        }

        if (meter.Freshness == Freshness.Live)
        {
            return meter;
        }

        var summary = await ReadCursorSummaryAsync(access, cancellationToken);
        return summary ?? meter;
    }

    private async Task<UsageMeter?> ReadCursorSummaryAsync(string access, CancellationToken cancellationToken)
    {
        var cookie = CursorUsage.SessionCookie(access);
        if (cookie is null)
        {
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, CursorUsage.SummaryUrl);
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var meter = CursorUsage.Parse(body);
            return meter.Freshness == Freshness.Live ? meter : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<string?> RefreshCursorAsync(string refresh, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, CursorAuth.TokenUrl)
        {
            Content = new StringContent(CursorAuth.RefreshBody(refresh), Encoding.UTF8, "application/json")
        };
        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var parsed = CursorAuth.ParseRefresh((int)response.StatusCode, body, refresh);
        if (parsed.SignedOut || parsed.Tokens is null)
        {
            await ClearCursorSessionAsync(cancellationToken);
            _loginError = parsed.Error;
            return null;
        }

        await _secrets.SetAsync(SecretNames.CursorAccess, parsed.Tokens.AccessToken, cancellationToken);
        await _secrets.SetAsync(SecretNames.CursorRefresh, parsed.Tokens.RefreshToken, cancellationToken);
        return parsed.Tokens.AccessToken;
    }

    private async Task<UsageMeter> ReadCopilotAsync(bool force, CancellationToken cancellationToken)
    {
        var now = _now();
        if (!force && now - _copilotFetchedAt < PollSchedule.Usage && _snapshot.Copilot.Freshness == Freshness.Live)
        {
            return _snapshot.Copilot;
        }

        var token = await _secrets.GetAsync(SecretNames.GitHubToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            token = await TryGhTokenAsync(cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return UsageMeter.Unconfigured();
        }

        try
        {
            var login = await GitHubLoginAsync(token, cancellationToken);
            if (login is null)
            {
                return UsageMeter.Missing("Sign in", "GitHub rejected the token.");
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://api.github.com/users/{Uri.EscapeDataString(login)}/settings/billing/premium_request/usage");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.UserAgent.ParseAdd("UsageHUD");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _copilotFetchedAt = now;
            return CopilotUsage.Parse((int)response.StatusCode, body);
        }
        catch (HttpRequestException exception)
        {
            return Keep(_snapshot.Copilot, exception.Message);
        }
        catch (JsonException)
        {
            return Keep(_snapshot.Copilot, "GitHub returned an unreadable usage response.");
        }
    }

    private async Task<string?> GitHubLoginAsync(string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.ParseAdd("UsageHUD");
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = System.Text.Json.JsonDocument.Parse(body);
        return JsonValues.String(document.RootElement, "login");
    }

    private async Task<string?> TryGhTokenAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _commands.RunAsync("gh", new[] { "auth", "token" }, cancellationToken);
            if (result.ExitCode != 0)
            {
                return null;
            }

            var token = result.StandardOutput.Trim();
            return token.Length == 0 ? null : token;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<UsageMeter> ReadClaudeAsync(DateTimeOffset now, bool force, CancellationToken cancellationToken)
    {
        if (!force && now - _claudeFetchedAt < PollSchedule.Claude && _snapshot.Claude.Freshness == Freshness.Live)
        {
            return _snapshot.Claude;
        }

        var credential = await ReadClaudeCredentialAsync(cancellationToken);
        if (credential.Kind != ClaudeCredentialKind.Token || credential.AccessToken is null)
        {
            var meter = ClaudeUsage.FromCredential(credential);
            if (credential.Kind == ClaudeCredentialKind.Expired && _snapshot.Claude.Freshness == Freshness.Live)
            {
                return _snapshot.Claude.AsStale();
            }

            return meter;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ClaudeUsage.UsageUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential.AccessToken);
            request.Headers.TryAddWithoutValidation("anthropic-beta", ClaudeUsage.BetaHeader);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Keep(_snapshot.Claude, $"Claude returned HTTP {(int)response.StatusCode}.");
            }

            _claudeFetchedAt = now;
            return ClaudeUsage.Parse(body);
        }
        catch (HttpRequestException exception)
        {
            return Keep(_snapshot.Claude, exception.Message);
        }
        catch (JsonException)
        {
            return Keep(_snapshot.Claude, "Claude returned an unreadable usage response.");
        }
    }

    private async Task<ClaudeCredential> ReadClaudeCredentialAsync(CancellationToken cancellationToken)
    {
        var now = _now();
        var credentialsPath = Path.Combine(_home, ".claude", ".credentials.json");
        var claudePath = Path.Combine(_home, ".claude.json");
        var credentials = _files.Read(credentialsPath);
        if (OperatingSystem.IsMacOS() && string.IsNullOrWhiteSpace(credentials))
        {
            credentials = await ReadMacClaudeKeychainAsync(cancellationToken);
        }

        return ClaudeCredentials.Parse(credentials, _files.Read(claudePath), now);
    }

    private async Task<string?> ReadMacClaudeKeychainAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _commands.RunAsync(
                "security",
                new[] { "find-generic-password", "-s", "Claude Code-credentials", "-w" },
                cancellationToken);
            return result.ExitCode == 0 ? result.StandardOutput.Trim() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<(IReadOnlyList<AgentCard> Cards, bool Configured)> ReadAgentsAsync(DateTimeOffset now, bool force, CancellationToken cancellationToken)
    {
        var interval = _snapshot.RunningCount > 0 ? PollSchedule.AgentsActive : PollSchedule.AgentsIdle;
        if (!force && now - _agentsFetchedAt < interval)
        {
            return (_snapshot.Agents, _snapshot.ShowAgents);
        }

        var apiKey = await _secrets.GetAsync(SecretNames.CursorApiKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return (Array.Empty<AgentCard>(), false);
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.cursor.com/v1/agents?limit=100");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return (_snapshot.Agents, true);
            }

            _agentsFetchedAt = now;
            return (AgentClassifier.Classify(body, now), true);
        }
        catch (Exception)
        {
            return (_snapshot.Agents, true);
        }
    }

    private async Task WatchCursorLoginAsync(CursorLoginStart start)
    {
        var deadline = start.StartedAt + PollSchedule.LoginTimeout;
        while (_now() < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            if (!ReferenceEquals(_login, start))
            {
                return;
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, CursorAuth.PollAddress(start));
                using var response = await _http.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();
                var poll = CursorAuth.ParsePoll((int)response.StatusCode, body);
                if (poll.Kind == CursorPollKind.Pending)
                {
                    continue;
                }

                if (poll.Kind == CursorPollKind.Approved && poll.Tokens is not null)
                {
                    await _secrets.SetAsync(SecretNames.CursorAccess, poll.Tokens.AccessToken, CancellationToken.None);
                    await _secrets.SetAsync(SecretNames.CursorRefresh, poll.Tokens.RefreshToken, CancellationToken.None);
                    _login = null;
                    _loginError = null;
                    await CollectAsync(CancellationToken.None, force: true);
                }
                else
                {
                    _login = null;
                    _loginError = poll.Error;
                }

                return;
            }
            catch (HttpRequestException)
            {
                // Keep polling until the deadline.
            }
        }

        if (ReferenceEquals(_login, start))
        {
            _login = null;
            _loginError = "Cursor sign-in timed out.";
        }
    }

    private async Task WatchCopilotDeviceAsync(DeviceCodeStart start)
    {
        if (string.IsNullOrWhiteSpace(_gitHubClientId))
        {
            return;
        }

        var deadline = _now() + PollSchedule.LoginTimeout;
        while (_now() < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(start.IntervalSeconds));
            if (!ReferenceEquals(_device, start))
            {
                return;
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, CopilotDevice.TokenUrl)
                {
                    Content = new StringContent(
                        CopilotDevice.TokenBody(_gitHubClientId, _gitHubClientSecret, start.DeviceCode),
                        Encoding.UTF8,
                        "application/x-www-form-urlencoded")
                };
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using var response = await _http.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();
                var poll = CopilotDevice.ParsePoll((int)response.StatusCode, body);
                if (poll.Kind == DevicePollKind.Pending)
                {
                    continue;
                }

                if (poll.Kind == DevicePollKind.Approved && poll.Token is not null)
                {
                    await _secrets.SetAsync(SecretNames.GitHubToken, poll.Token, CancellationToken.None);
                    _device = null;
                    _copilotError = null;
                    await CollectAsync(CancellationToken.None, force: true);
                }
                else
                {
                    _device = null;
                    _copilotError = poll.Error;
                }

                return;
            }
            catch (HttpRequestException)
            {
                // Keep polling until the deadline.
            }
        }

        if (ReferenceEquals(_device, start))
        {
            _device = null;
            _copilotError = "GitHub sign-in timed out.";
        }
    }

    private async Task ClearCursorSessionAsync(CancellationToken cancellationToken)
    {
        await _secrets.DeleteAsync(SecretNames.CursorAccess, cancellationToken);
        await _secrets.DeleteAsync(SecretNames.CursorRefresh, cancellationToken);
    }

    private static UsageMeter Keep(UsageMeter previous, string detail)
    {
        if (previous.Freshness is Freshness.Live or Freshness.Cached or Freshness.Stale)
        {
            return previous.AsStale() with { Detail = detail };
        }

        return UsageMeter.Missing("Unavailable", detail);
    }

    public async ValueTask DisposeAsync()
    {
        if (_loop is not null)
        {
            await _loop.CancelAsync();
            _loop.Dispose();
        }

        _gate.Dispose();
    }
}
