namespace Hud.Core;

public enum Freshness
{
    Live,
    Cached,
    Stale,
    Error
}

public sealed record UsageWindow(string Name, double PercentUsed, DateTimeOffset? ResetsAt);

public sealed record UsageMeter(
    double? PercentUsed,
    string Summary,
    Freshness Freshness,
    string? Detail,
    DateTimeOffset? ResetsAt,
    IReadOnlyList<UsageWindow> Windows)
{
    public static UsageMeter Missing(string summary, string? detail = null) =>
        new(null, summary, Freshness.Error, detail, null, Array.Empty<UsageWindow>());

    public UsageMeter AsStale() => this with { Freshness = Freshness.Stale };
}

public enum AgentState
{
    Running,
    Completed
}

public sealed record AgentCard(
    string Id,
    string Name,
    AgentState State,
    DateTimeOffset UpdatedAt,
    string? Url);

public sealed record Snapshot(
    DateTimeOffset FetchedAt,
    UsageMeter Cursor,
    UsageMeter Copilot,
    UsageMeter Claude,
    IReadOnlyList<AgentCard> Agents,
    string? Headline)
{
    public static Snapshot Empty(DateTimeOffset now) => new(
        now,
        UsageMeter.Missing("Sign in"),
        UsageMeter.Missing("Sign in"),
        UsageMeter.Missing("Sign in"),
        Array.Empty<AgentCard>(),
        null);

    public int RunningCount => Agents.Count(agent => agent.State == AgentState.Running);
}

public sealed record AuthStatus(
    bool CursorSignedIn,
    bool CursorApiKeySet,
    bool CopilotSignedIn,
    string Claude,
    string? CursorLoginUrl,
    string? CursorLoginError,
    string? CopilotUserCode,
    string? CopilotVerificationUri,
    string? CopilotError);
