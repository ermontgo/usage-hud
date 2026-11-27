using System.Text.Json;

namespace Hud.Core;

public enum ClaudeCredentialKind
{
    Missing,
    ApiKey,
    Expired,
    Token
}

public sealed record ClaudeCredential(ClaudeCredentialKind Kind, string? AccessToken);

public static class ClaudeCredentials
{
    public static ClaudeCredential Parse(string? credentialsJson, string? claudeJson, DateTimeOffset now)
    {
        var oauth = ReadOauth(credentialsJson);
        if (oauth.AccessToken is not null)
        {
            if (oauth.ExpiresAt is not null && oauth.ExpiresAt <= now)
            {
                return new ClaudeCredential(ClaudeCredentialKind.Expired, null);
            }

            return new ClaudeCredential(ClaudeCredentialKind.Token, oauth.AccessToken);
        }

        if (HasApiKey(credentialsJson) || HasApiKey(claudeJson))
        {
            return new ClaudeCredential(ClaudeCredentialKind.ApiKey, null);
        }

        return new ClaudeCredential(ClaudeCredentialKind.Missing, null);
    }

    private static (string? AccessToken, DateTimeOffset? ExpiresAt) ReadOauth(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("claudeAiOauth", out var oauth) || oauth.ValueKind != JsonValueKind.Object)
            {
                return (null, null);
            }

            var token = JsonValues.String(oauth, "accessToken");
            var expires = JsonValues.UnixMilliseconds(oauth, "expiresAt");
            return (string.IsNullOrWhiteSpace(token) ? null : token, expires);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static bool HasApiKey(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var key = JsonValues.String(document.RootElement, "primaryApiKey");
            return !string.IsNullOrWhiteSpace(key);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

public static class ClaudeUsage
{
    public const string UsageUrl = "https://api.anthropic.com/api/oauth/usage";
    public const string BetaHeader = "oauth-2025-04-20";

    public static UsageMeter FromCredential(ClaudeCredential credential)
    {
        return credential.Kind switch
        {
            ClaudeCredentialKind.ApiKey => new UsageMeter(null, "API key", Freshness.Live, "This Claude login has no plan windows.", null, Array.Empty<UsageWindow>()),
            ClaudeCredentialKind.Expired => UsageMeter.Missing("Stale", "Claude Code session expired. Open Claude Code to refresh it."),
            ClaudeCredentialKind.Missing => UsageMeter.Missing("Sign in", "Sign in with Claude Code."),
            _ => UsageMeter.Missing("Unavailable")
        };
    }

    public static UsageMeter Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var windows = new List<UsageWindow>();
        AddWindow(windows, root, "five_hour", "5-hour");
        AddWindow(windows, root, "seven_day", "7-day");
        var headline = windows.Where(window => window.Name is "5-hour" or "7-day").ToArray();
        if (headline.Length == 0)
        {
            return UsageMeter.Missing("Unavailable", "Claude did not return plan windows.");
        }

        AddWindow(windows, root, "seven_day_opus", "Opus week");
        var tightest = headline.MaxBy(window => window.PercentUsed)!;
        return new UsageMeter(
            tightest.PercentUsed,
            TextFormat.Percent(tightest.PercentUsed),
            Freshness.Live,
            null,
            tightest.ResetsAt,
            windows);
    }

    private static void AddWindow(List<UsageWindow> windows, JsonElement root, string property, string name)
    {
        if (!root.TryGetProperty(property, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var utilization = JsonValues.Number(element, "utilization");
        if (utilization is null)
        {
            return;
        }

        windows.Add(new UsageWindow(name, utilization.Value, JsonValues.Iso(element, "resets_at")));
    }
}
