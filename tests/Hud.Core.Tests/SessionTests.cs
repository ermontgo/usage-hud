using System.Net;
using System.Text;
using System.Text.Json;
using Hud.Core;
using Hud.Worker;

namespace Hud.Core.Tests;

public class SessionTests
{
    [Fact]
    public async Task Keychain_store_uses_the_security_tool_without_a_shell()
    {
        var commands = new RecordingCommands();
        var store = new MacKeychainSecretStore(commands);
        await store.SetAsync("cursor.refresh", "refresh-secret", CancellationToken.None);
        commands.Next = new CommandResult(0, "refresh-secret\n", "");
        var value = await store.GetAsync("cursor.refresh", CancellationToken.None);

        Assert.Equal("refresh-secret", value);
        Assert.Equal("security", commands.Calls[0].FileName);
        Assert.Contains("-w", commands.Calls[0].Args);
        Assert.DoesNotContain(commands.Calls[0].Args, arg => arg.Contains("sh -c"));
    }

    [Fact]
    public async Task Session_reads_each_source_and_announces_a_finished_agent()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var clock = now;
        var home = Path.Combine(Path.GetTempPath(), "usage-hud-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(home, ".claude"));
        await File.WriteAllTextAsync(
            Path.Combine(home, ".claude", ".credentials.json"),
            """{"claudeAiOauth":{"accessToken":"claude-token","expiresAt":1893456000000}}""");

        var secrets = new MemorySecretStore();
        await secrets.SetAsync(SecretNames.CursorAccess, Token(1893456000), CancellationToken.None);
        await secrets.SetAsync(SecretNames.CursorRefresh, "refresh-token", CancellationToken.None);
        await secrets.SetAsync(SecretNames.CursorApiKey, "cursor-key", CancellationToken.None);
        await secrets.SetAsync(SecretNames.GitHubToken, "github-token", CancellationToken.None);

        var handler = new ScriptHandler();
        var session = new HudSession(
            new HttpClient(handler),
            secrets,
            new PhysicalTextFiles(),
            new RecordingCommands(),
            home,
            now: () => clock);

        handler.Agents = "ACTIVE";
        await session.CollectAsync(CancellationToken.None, force: true);
        Assert.Equal("15.5%", session.Current.Cursor.Summary);
        Assert.Equal("10%", session.Current.Copilot.Summary);
        Assert.Equal("40%", session.Current.Claude.Summary);
        Assert.Equal(1, session.Current.RunningCount);
        Assert.Null(session.Current.Headline);
        Assert.Contains(handler.Requests, request => request.Contains("GetCurrentPeriodUsage"));
        Assert.DoesNotContain(handler.Requests, request => request.Contains("oauth/token") && request.Contains("anthropic"));

        clock = clock.AddMinutes(2);
        handler.Agents = "IDLE";
        await session.CollectAsync(CancellationToken.None, force: true);
        Assert.Equal("Done: Billing", session.Current.Headline);
        Assert.Equal(AgentState.Completed, Assert.Single(session.Current.Agents).State);
    }

    [Fact]
    public async Task Expired_cursor_access_token_is_refreshed_into_the_secret_store()
    {
        var secrets = new MemorySecretStore();
        await secrets.SetAsync(SecretNames.CursorAccess, Token(1), CancellationToken.None);
        await secrets.SetAsync(SecretNames.CursorRefresh, "old-refresh", CancellationToken.None);
        var handler = new ScriptHandler { RequireRefreshedCursor = true };
        var session = new HudSession(
            new HttpClient(handler),
            secrets,
            new MemoryTextFiles(new Dictionary<string, string>()),
            new RecordingCommands(),
            Path.GetTempPath(),
            now: () => DateTimeOffset.Parse("2026-11-27T12:00:00Z"));

        await session.CollectAsync(CancellationToken.None, force: true);
        Assert.Equal("15.5%", session.Current.Cursor.Summary);
        Assert.Equal("new-access", await secrets.GetAsync(SecretNames.CursorAccess, CancellationToken.None));
        Assert.Equal("new-refresh", await secrets.GetAsync(SecretNames.CursorRefresh, CancellationToken.None));
    }

    [Fact]
    public async Task Cursor_summary_fills_in_when_period_usage_has_no_plan()
    {
        var secrets = new MemorySecretStore();
        var header = Pkce.Base64Url(Encoding.UTF8.GetBytes("""{"alg":"none"}"""));
        var payload = Pkce.Base64Url(Encoding.UTF8.GetBytes("""{"sub":"auth0|user_123","exp":1893456000}"""));
        await secrets.SetAsync(SecretNames.CursorAccess, $"{header}.{payload}.sig", CancellationToken.None);
        await secrets.SetAsync(SecretNames.CursorRefresh, "refresh-token", CancellationToken.None);
        var handler = new ScriptHandler { PeriodUsage = """{"enabled":true}""" };
        var session = new HudSession(
            new HttpClient(handler),
            secrets,
            new MemoryTextFiles(new Dictionary<string, string>()),
            new RecordingCommands(),
            Path.GetTempPath(),
            now: () => DateTimeOffset.Parse("2026-11-27T12:00:00Z"));

        await session.CollectAsync(CancellationToken.None, force: true);
        Assert.Equal("40%", session.Current.Cursor.Summary);
        Assert.True(session.Current.Cursor.Configured);
        Assert.False(session.Current.Copilot.Configured);
        Assert.False(session.Current.Claude.Configured);
        Assert.False(session.Current.ShowAgents);
        Assert.Contains(handler.Requests, request => request.Contains("usage-summary"));
    }

    [Fact]
    public async Task Local_api_rejects_a_missing_token_and_returns_the_snapshot()
    {
        var session = new HudSession(
            new HttpClient(new ScriptHandler()),
            new MemorySecretStore(),
            new MemoryTextFiles(new Dictionary<string, string>()),
            new RecordingCommands(),
            Path.GetTempPath());
        var token = "local-token";
        await using var api = new LocalApi(session, token, LocalApi.FreePort());
        using var stop = new CancellationTokenSource();
        var run = api.RunAsync(stop.Token);
        using var http = new HttpClient();

        var denied = await http.GetAsync($"http://127.0.0.1:{api.Port}/snapshot");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var request = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{api.Port}/snapshot");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var allowed = await http.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var body = await allowed.Content.ReadAsStringAsync();
        Assert.Contains("Sign in", body);

        stop.Cancel();
        await api.DisposeAsync();
        try
        {
            await run.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (OperationCanceledException)
        {
            // The listener closed.
        }
    }

    private static string Token(long exp)
    {
        var header = Pkce.Base64Url(Encoding.UTF8.GetBytes("""{"alg":"none"}"""));
        var payload = Pkce.Base64Url(Encoding.UTF8.GetBytes($"{{\"exp\":{exp}}}"));
        return $"{header}.{payload}.sig";
    }

    private sealed class RecordingCommands : ICommandRunner
    {
        public List<(string FileName, IReadOnlyList<string> Args)> Calls { get; } = new();
        public CommandResult Next { get; set; } = new(0, "", "");

        public Task<CommandResult> RunAsync(string fileName, IReadOnlyList<string> args, CancellationToken cancellationToken)
        {
            Calls.Add((fileName, args.ToArray()));
            return Task.FromResult(Next);
        }
    }

    private sealed class ScriptHandler : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();
        public string Agents { get; set; } = "ACTIVE";
        public string PeriodUsage { get; set; } = """{"billingCycleEnd":"1771077734000","planUsage":{"totalPercentUsed":15.48}}""";
        public bool RequireRefreshedCursor { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri?.ToString() ?? "";
            Requests.Add(url);
            if (url.Contains("oauth/token"))
            {
                return Task.FromResult(Json(200, """{"access_token":"new-access","refresh_token":"new-refresh","shouldLogout":false}"""));
            }

            if (url.Contains("GetCurrentPeriodUsage"))
            {
                var header = request.Headers.Authorization?.Parameter;
                if (RequireRefreshedCursor && header != "new-access")
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                }

                return Task.FromResult(Json(200, PeriodUsage));
            }

            if (url.Contains("usage-summary"))
            {
                return Task.FromResult(Json(200, """{"individualUsage":{"plan":{"includedSpend":8000,"limit":20000}}}"""));
            }

            if (url.EndsWith("/user", StringComparison.Ordinal))
            {
                return Task.FromResult(Json(200, """{"login":"ada"}"""));
            }

            if (url.Contains("premium_request/usage"))
            {
                return Task.FromResult(Json(200, """{"usageItems":[{"sku":"Copilot Premium Request","grossQuantity":30,"limit":300}]}"""));
            }

            if (url.Contains("api.anthropic.com/api/oauth/usage"))
            {
                Assert.Equal("Bearer claude-token", request.Headers.Authorization?.ToString());
                Assert.Equal("oauth-2025-04-20", request.Headers.GetValues("anthropic-beta").Single());
                return Task.FromResult(Json(200, """{"five_hour":{"utilization":10,"resets_at":"2026-11-27T15:00:00Z"},"seven_day":{"utilization":40,"resets_at":"2026-12-01T00:00:00Z"}}"""));
            }

            if (url.Contains("api.cursor.com/v1/agents"))
            {
                Assert.Equal("Bearer cursor-key", request.Headers.Authorization?.ToString());
                return Task.FromResult(Json(200, $$$"""{"items":[{"id":"run","name":"Billing","status":"{{{Agents}}}","updatedAt":"2026-11-27T11:50:00Z"}]}"""));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static HttpResponseMessage Json(int status, string body) =>
            new((HttpStatusCode)status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
    }
}
