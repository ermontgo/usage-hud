using System.Text.Json;

namespace Hud.Core;

public static class CursorUsage
{
    public const string UsageUrl = "https://api2.cursor.sh/aiserver.v1.DashboardService/GetCurrentPeriodUsage";

    public static UsageMeter Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("planUsage", out var plan) || plan.ValueKind != JsonValueKind.Object)
        {
            return UsageMeter.Missing("Unavailable", "Cursor did not return included usage.");
        }

        var percent = JsonValues.Number(plan, "totalPercentUsed");
        if (percent is null)
        {
            return UsageMeter.Missing("Unavailable", "Cursor did not return included usage.");
        }

        var resets = JsonValues.UnixMilliseconds(root, "billingCycleEnd");
        var message = JsonValues.String(root, "displayMessage");
        return new UsageMeter(percent, TextFormat.Percent(percent), Freshness.Live, message, resets, Array.Empty<UsageWindow>());
    }
}
