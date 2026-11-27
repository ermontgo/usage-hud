using System.Text;
using System.Text.Json;

namespace Hud.Core;

public static class Jwt
{
    public static DateTimeOffset? Expiry(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
        {
            return null;
        }

        try
        {
            using var document = Payload(token);
            if (document is null || !document.RootElement.TryGetProperty("exp", out var exp))
            {
                return null;
            }

            long seconds = exp.ValueKind switch
            {
                JsonValueKind.Number => exp.GetInt64(),
                JsonValueKind.String when long.TryParse(exp.GetString(), out var parsed) => parsed,
                _ => 0
            };

            return seconds == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Claim(string token, string name)
    {
        try
        {
            using var document = Payload(token);
            return document is null ? null : JsonValues.String(document.RootElement, name);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonDocument? Payload(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
        {
            return null;
        }

        var payload = Encoding.UTF8.GetString(Pkce.Base64UrlDecode(parts[1]));
        return JsonDocument.Parse(payload);
    }

    public static string? UserId(string token)
    {
        var subject = Claim(token, "sub");
        if (string.IsNullOrWhiteSpace(subject))
        {
            return null;
        }

        var separator = subject.LastIndexOf('|');
        var userId = separator >= 0 ? subject[(separator + 1)..] : subject;
        return string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();
    }

    public static bool NeedsRefresh(string? accessToken, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return true;
        }

        var expiry = Expiry(accessToken);
        if (expiry is null)
        {
            return false;
        }

        return expiry.Value - now <= PollSchedule.TokenRefreshSkew;
    }
}
