using System.Globalization;
using System.Text.Json;

namespace Hud.Core;

public static class AgentClassifier
{
    public static IReadOnlyList<AgentCard> Classify(string json, DateTimeOffset now)
    {
        using var document = JsonDocument.Parse(json);
        if (!TryGetItems(document.RootElement, out var items))
        {
            return Array.Empty<AgentCard>();
        }

        var cards = new List<AgentCard>();
        foreach (var item in items.EnumerateArray())
        {
            var card = ClassifyItem(item, now);
            if (card is not null)
            {
                cards.Add(card);
            }
        }

        return cards
            .OrderBy(card => card.State == AgentState.Running ? 0 : 1)
            .ThenByDescending(card => card.UpdatedAt)
            .ToArray();
    }

    public static AgentCard? ClassifyItem(JsonElement item, DateTimeOffset now)
    {
        var status = ReadString(item, "status") ?? "";
        var updatedAt = ReadTime(item, "updatedAt") ?? ReadTime(item, "updated_at") ?? now;
        var id = ReadString(item, "id") ?? "";
        if (id.Length == 0)
        {
            return null;
        }

        var name = ReadString(item, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "Agent";
        }

        var url = ReadString(item, "url");
        if (status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new AgentCard(id, name, AgentState.Running, updatedAt, url);
        }

        if (status.Equals("IDLE", StringComparison.OrdinalIgnoreCase)
            && now - updatedAt <= PollSchedule.RecentCompleted)
        {
            return new AgentCard(id, name, AgentState.Completed, updatedAt, url);
        }

        return null;
    }

    private static bool TryGetItems(JsonElement root, out JsonElement items)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            items = root;
            return true;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("items", out items) && items.ValueKind == JsonValueKind.Array)
            {
                return true;
            }

            if (root.TryGetProperty("agents", out items) && items.ValueKind == JsonValueKind.Array)
            {
                return true;
            }
        }

        items = default;
        return false;
    }

    private static string? ReadString(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static DateTimeOffset? ReadTime(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed;
        }

        return null;
    }
}

public sealed record AgentAttention(string? Headline, DateTimeOffset? Until)
{
    public static AgentAttention None { get; } = new(null, null);

    public string? Visible(DateTimeOffset now) =>
        Headline is not null && Until is not null && now < Until ? Headline : null;

    public static AgentAttention Next(
        IReadOnlyList<AgentCard> previous,
        IReadOnlyList<AgentCard> current,
        DateTimeOffset now,
        AgentAttention existing)
    {
        if (existing.Visible(now) is not null)
        {
            return existing;
        }

        var previouslyRunning = previous
            .Where(agent => agent.State == AgentState.Running)
            .Select(agent => agent.Id)
            .ToHashSet(StringComparer.Ordinal);

        var finished = current.FirstOrDefault(agent =>
            agent.State == AgentState.Completed && previouslyRunning.Contains(agent.Id));

        if (finished is null)
        {
            return None;
        }

        return new AgentAttention($"Done: {finished.Name}", now + PollSchedule.DoneHeadline);
    }
}
