using System.Text.Json;

namespace Hud.Core;

public sealed record DeviceCodeStart(string UserCode, string VerificationUri, string DeviceCode, int IntervalSeconds);

public enum DevicePollKind
{
    Pending,
    Approved,
    Failed
}

public sealed record DevicePoll(DevicePollKind Kind, string? Token, string? Error);

public static class CopilotDevice
{
    public const string DeviceUrl = "https://github.com/login/device/code";
    public const string TokenUrl = "https://github.com/login/oauth/access_token";

    public static string DeviceBody(string clientId) =>
        $"client_id={Uri.EscapeDataString(clientId)}&scope={Uri.EscapeDataString("read:user")}";

    public static string TokenBody(string clientId, string? clientSecret, string deviceCode)
    {
        var body =
            $"client_id={Uri.EscapeDataString(clientId)}&device_code={Uri.EscapeDataString(deviceCode)}&grant_type={Uri.EscapeDataString("urn:ietf:params:oauth:grant-type:device_code")}";
        if (!string.IsNullOrWhiteSpace(clientSecret))
        {
            body += $"&client_secret={Uri.EscapeDataString(clientSecret)}";
        }

        return body;
    }

    public static DeviceCodeStart ParseStart(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var userCode = JsonValues.String(root, "user_code") ?? throw new InvalidOperationException("GitHub did not return a device code.");
        var uri = JsonValues.String(root, "verification_uri") ?? "https://github.com/login/device";
        var deviceCode = JsonValues.String(root, "device_code") ?? throw new InvalidOperationException("GitHub did not return a device code.");
        var interval = (int)(JsonValues.Number(root, "interval") ?? 5);
        return new DeviceCodeStart(userCode, uri, deviceCode, Math.Max(interval, 1));
    }

    public static DevicePoll ParsePoll(int statusCode, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var token = JsonValues.String(root, "access_token");
            if (!string.IsNullOrWhiteSpace(token))
            {
                return new DevicePoll(DevicePollKind.Approved, token, null);
            }

            var error = JsonValues.String(root, "error");
            if (error is "authorization_pending" or "slow_down")
            {
                return new DevicePoll(DevicePollKind.Pending, null, null);
            }

            if (!string.IsNullOrWhiteSpace(error))
            {
                return new DevicePoll(DevicePollKind.Failed, null, error);
            }
        }
        catch (JsonException)
        {
            // Fall through to the status code.
        }

        if (statusCode < 200 || statusCode >= 300)
        {
            return new DevicePoll(DevicePollKind.Failed, null, $"GitHub sign-in failed (HTTP {statusCode}).");
        }

        return new DevicePoll(DevicePollKind.Failed, null, "GitHub sign-in failed.");
    }
}
