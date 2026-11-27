using System.Text.Json;

namespace Hud.Core;

public sealed record CursorTokens(string AccessToken, string RefreshToken);

public sealed record CursorLoginStart(string Url, string Uuid, string Verifier, DateTimeOffset StartedAt);

public enum CursorPollKind
{
    Pending,
    Approved,
    Failed
}

public sealed record CursorPoll(CursorPollKind Kind, CursorTokens? Tokens, string? Error);

public static class CursorAuth
{
    public const string ClientId = "KbZUR41cY7W6zRSdpSUJ7I7mLYBKOCmB";
    public const string LoginUrl = "https://cursor.com/loginDeepControl";
    public const string PollUrl = "https://api2.cursor.sh/auth/poll";
    public const string TokenUrl = "https://api2.cursor.sh/oauth/token";

    public static CursorLoginStart Begin(DateTimeOffset now)
    {
        var (verifier, challenge) = Pkce.Create();
        var uuid = Guid.NewGuid().ToString();
        var url =
            $"{LoginUrl}?challenge={Uri.EscapeDataString(challenge)}&uuid={Uri.EscapeDataString(uuid)}&mode=login&redirectTarget=cli";
        return new CursorLoginStart(url, uuid, verifier, now);
    }

    public static string PollAddress(CursorLoginStart start) =>
        $"{PollUrl}?uuid={Uri.EscapeDataString(start.Uuid)}&verifier={Uri.EscapeDataString(start.Verifier)}";

    public static CursorPoll ParsePoll(int statusCode, string body)
    {
        if (statusCode == 404)
        {
            return new CursorPoll(CursorPollKind.Pending, null, null);
        }

        if (statusCode < 200 || statusCode >= 300)
        {
            return new CursorPoll(CursorPollKind.Failed, null, $"Cursor sign-in failed (HTTP {statusCode}).");
        }

        var tokens = ParseTokens(body);
        return tokens is null
            ? new CursorPoll(CursorPollKind.Failed, null, "Cursor sign-in did not return a session.")
            : new CursorPoll(CursorPollKind.Approved, tokens, null);
    }

    public static CursorRefresh ParseRefresh(int statusCode, string body, string currentRefreshToken)
    {
        if (statusCode < 200 || statusCode >= 300)
        {
            return CursorRefresh.Failed($"Cursor session refresh failed (HTTP {statusCode}).");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var shouldLogout = root.TryGetProperty("shouldLogout", out var flag)
                && flag.ValueKind == JsonValueKind.True;
            var access = FirstString(root, "access_token", "accessToken");
            var refresh = FirstString(root, "refresh_token", "refreshToken");
            if (shouldLogout || string.IsNullOrWhiteSpace(access))
            {
                return CursorRefresh.Rejected();
            }

            return CursorRefresh.Ok(new CursorTokens(access, string.IsNullOrWhiteSpace(refresh) ? currentRefreshToken : refresh));
        }
        catch (JsonException)
        {
            return CursorRefresh.Failed("Cursor session refresh returned an unreadable response.");
        }
    }

    public static string RefreshBody(string refreshToken) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = ClientId,
            ["refresh_token"] = refreshToken
        });

    private static CursorTokens? ParseTokens(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var access = FirstString(root, "accessToken", "access_token");
            var refresh = FirstString(root, "refreshToken", "refresh_token");
            if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh))
            {
                return null;
            }

            return new CursorTokens(access, refresh);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FirstString(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            var value = JsonValues.String(root, name);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}

public sealed record CursorRefresh(bool SignedOut, CursorTokens? Tokens, string? Error)
{
    public static CursorRefresh Ok(CursorTokens tokens) => new(false, tokens, null);
    public static CursorRefresh Rejected() => new(true, null, "Cursor session expired. Sign in again.");
    public static CursorRefresh Failed(string error) => new(false, null, error);
}
