using System.Text.Json;

namespace Hud.Core;

public static class AdaptiveCardBuilder
{
    public const string DefinitionId = "UsageHud";

    public static string Template() => """
        {
          "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
          "type": "AdaptiveCard",
          "version": "1.5",
          "body": [
            {
              "type": "TextBlock",
              "text": "${headline}",
              "weight": "Bolder",
              "wrap": true
            },
            {
              "type": "ColumnSet",
              "columns": [
                {
                  "type": "Column",
                  "width": "stretch",
                  "$when": "${cursorOn}",
                  "items": [
                    { "type": "TextBlock", "text": "Cursor", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${cursor}", "weight": "Bolder" }
                  ]
                },
                {
                  "type": "Column",
                  "width": "stretch",
                  "$when": "${copilotOn}",
                  "items": [
                    { "type": "TextBlock", "text": "Copilot", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${copilot}", "weight": "Bolder" }
                  ]
                },
                {
                  "type": "Column",
                  "width": "stretch",
                  "$when": "${claudeOn}",
                  "items": [
                    { "type": "TextBlock", "text": "Claude", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${claude}", "weight": "Bolder" }
                  ]
                }
              ]
            },
            {
              "type": "TextBlock",
              "$when": "${agentsOn}",
              "text": "${agentsSummary}",
              "spacing": "Small"
            },
            {
              "type": "Container",
              "$when": "${$host.widgetSize == \"medium\"}",
              "items": [
                { "type": "TextBlock", "$when": "${cursorDetailOn}", "text": "${cursorDetail}", "wrap": true, "size": "Small", "isSubtle": true },
                { "type": "TextBlock", "$when": "${copilotDetailOn}", "text": "${copilotDetail}", "wrap": true, "size": "Small", "isSubtle": true },
                { "type": "TextBlock", "$when": "${claudeDetailOn}", "text": "${claudeDetail}", "wrap": true, "size": "Small", "isSubtle": true },
                { "type": "TextBlock", "$when": "${agentsOn}", "text": "${agentLines}", "wrap": true }
              ]
            }
          ],
          "actions": [
            { "type": "Action.Execute", "title": "Settings", "verb": "openSettings" }
          ]
        }
        """;

    public static string Data(Snapshot snapshot, DateTimeOffset now)
    {
        var payload = new
        {
            headline = snapshot.Headline ?? (AnyConfigured(snapshot) ? "Usage HUD" : "Set up Usage HUD"),
            cursor = snapshot.Cursor.Summary,
            copilot = snapshot.Copilot.Summary,
            claude = snapshot.Claude.Summary,
            cursorOn = snapshot.Cursor.Configured,
            copilotOn = snapshot.Copilot.Configured,
            claudeOn = snapshot.Claude.Configured,
            cursorDetail = Detail(snapshot.Cursor),
            copilotDetail = Detail(snapshot.Copilot),
            claudeDetail = Detail(snapshot.Claude),
            cursorDetailOn = HasDetail(snapshot.Cursor),
            copilotDetailOn = HasDetail(snapshot.Copilot),
            claudeDetailOn = HasDetail(snapshot.Claude),
            agentsOn = snapshot.ShowAgents,
            agentsSummary = AgentsSummary(snapshot),
            agentLines = AgentLines(snapshot, now)
        };

        return JsonSerializer.Serialize(payload);
    }

    private static string Detail(UsageMeter meter) => meter.Detail ?? "";

    private static bool HasDetail(UsageMeter meter) =>
        meter.Configured && !string.IsNullOrWhiteSpace(meter.Detail);

    private static bool AnyConfigured(Snapshot snapshot) =>
        snapshot.Cursor.Configured || snapshot.Copilot.Configured || snapshot.Claude.Configured || snapshot.ShowAgents;

    public static string AgentsSummary(Snapshot snapshot)
    {
        var running = snapshot.RunningCount;
        return running == 1 ? "1 running" : $"{running} running";
    }

    public static string AgentLines(Snapshot snapshot, DateTimeOffset now)
    {
        if (snapshot.Agents.Count == 0)
        {
            return "No recent agents";
        }

        return string.Join('\n', snapshot.Agents.Take(6).Select(agent =>
        {
            var state = agent.State == AgentState.Running ? "Running" : "Done";
            return $"{state} · {agent.Name} · {TextFormat.Age(agent.UpdatedAt, now)}";
        }));
    }
}
