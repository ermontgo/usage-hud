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
            var payload = Encoding.UTF8.GetString(Pkce.Base64UrlDecode(parts[1]));
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("exp", out var exp))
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
