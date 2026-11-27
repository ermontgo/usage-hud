using System.Text.Json;

namespace Hud.Core;

public static class CursorUsage
{
    public const string UsageUrl = "https://api2.cursor.sh/aiserver.v1.DashboardService/GetCurrentPeriodUsage";
    public const string SummaryUrl = "https://cursor.com/api/usage-summary";

    public static UsageMeter Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var plan = Plan(root);
        if (plan is null)
        {
            return UsageMeter.Missing("Unavailable", "Cursor did not return included usage.");
        }

        var percent = IncludedPercent(plan.Value);
        var resets = JsonValues.UnixMilliseconds(root, "billingCycleEnd")
            ?? JsonValues.UnixMilliseconds(plan.Value, "billingCycleEnd");
        var message = JsonValues.String(root, "displayMessage")
            ?? JsonValues.String(plan.Value, "displayMessage");
        return new UsageMeter(percent, TextFormat.Percent(percent), Freshness.Live, message, resets, Array.Empty<UsageWindow>());
    }

    public static string? SessionCookie(string accessToken)
    {
        var userId = Jwt.UserId(accessToken);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return "WorkosCursorSessionToken=" + Uri.EscapeDataString($"{userId}::{accessToken}");
    }

    private static JsonElement? Plan(JsonElement root)
    {
        var plan = Object(root, "planUsage", "plan_usage", "plan");
        if (plan is not null)
        {
            return plan;
        }

        if (!root.TryGetProperty("individualUsage", out var individual) || individual.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return Object(individual, "plan", "overall");
    }

    private static JsonElement? Object(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object)
            {
                return value;
            }
        }

        return null;
    }

    private static double IncludedPercent(JsonElement plan)
    {
        var limit = Number(plan, "limit");
        var included = Number(plan, "includedSpend", "included_spend");
        var remaining = Number(plan, "remaining");
        if (limit is > 0)
        {
            var spent = included
                ?? Number(plan, "used")
                ?? (remaining is null ? 0 : Math.Max(0, limit.Value - remaining.Value));
            return Math.Min(100, spent / limit.Value * 100);
        }

        var total = Number(plan, "totalPercentUsed", "total_percent_used");
        if (total is not null)
        {
            return total.Value;
        }

        var auto = Number(plan, "autoPercentUsed", "auto_percent_used");
        var api = Number(plan, "apiPercentUsed", "api_percent_used");
        if (auto is not null || api is not null)
        {
            return Math.Max(auto ?? 0, api ?? 0);
        }

        return 0;
    }

    private static double? Number(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            var value = JsonValues.Number(element, name);
            if (value is not null)
            {
                return value;
            }
        }

        return null;
    }
}
