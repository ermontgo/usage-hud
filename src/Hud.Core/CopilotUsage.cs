using System.Text.Json;

namespace Hud.Core;

public static class CopilotUsage
{
    public static UsageMeter Parse(int statusCode, string body)
    {
        if (statusCode == 404 || LooksLikeOrganizationPlan(statusCode, body))
        {
            return new UsageMeter(null, "Org plan", Freshness.Live, "Copilot is billed by an organization.", null, Array.Empty<UsageWindow>());
        }

        if (statusCode < 200 || statusCode >= 300)
        {
            return UsageMeter.Missing("Unavailable", $"GitHub returned HTTP {statusCode}.");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        if (!root.TryGetProperty("usageItems", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return UsageMeter.Missing("Unavailable", "GitHub did not return premium-request usage.");
        }

        double used = 0;
        double? sharedLimit = null;
        var limitsDiffer = false;
        var sawPremium = false;
        foreach (var item in items.EnumerateArray())
        {
            var sku = JsonValues.String(item, "sku") ?? "";
            if (sku.IndexOf("Premium", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            sawPremium = true;
            used += JsonValues.Number(item, "grossQuantity") ?? 0;
            var limit = JsonValues.Number(item, "limit");
            if (limit is null)
            {
                continue;
            }

            if (sharedLimit is null)
            {
                sharedLimit = limit;
            }
            else if (Math.Abs(sharedLimit.Value - limit.Value) > 0.001)
            {
                limitsDiffer = true;
            }
        }

        if (!sawPremium)
        {
            return new UsageMeter(0, "0%", Freshness.Live, "No premium requests in this period.", null, Array.Empty<UsageWindow>());
        }

        if (sharedLimit is null || sharedLimit <= 0 || limitsDiffer)
        {
            var count = used.ToString("0.##");
            return new UsageMeter(null, $"{count} used", Freshness.Live, "GitHub did not report a single allowance.", null, Array.Empty<UsageWindow>());
        }

        var percent = used / sharedLimit.Value * 100;
        return new UsageMeter(percent, TextFormat.Percent(percent), Freshness.Live, $"{used:0.##} of {sharedLimit:0.##}", null, Array.Empty<UsageWindow>());
    }

    private static bool LooksLikeOrganizationPlan(int statusCode, string body)
    {
        if (statusCode is not (403 or 404 or 422))
        {
            return false;
        }

        var text = body.ToLowerInvariant();
        return text.Contains("organization") || text.Contains("enterprise") || text.Contains("not included");
    }
}
