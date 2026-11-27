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
                  "items": [
                    { "type": "TextBlock", "text": "Cursor", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${cursor}", "weight": "Bolder" }
                  ]
                },
                {
                  "type": "Column",
                  "width": "stretch",
                  "items": [
                    { "type": "TextBlock", "text": "Copilot", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${copilot}", "weight": "Bolder" }
                  ]
                },
                {
                  "type": "Column",
                  "width": "stretch",
                  "items": [
                    { "type": "TextBlock", "text": "Claude", "isSubtle": true, "size": "Small" },
                    { "type": "TextBlock", "text": "${claude}", "weight": "Bolder" }
                  ]
                }
              ]
            },
            {
              "type": "TextBlock",
              "text": "${agentsSummary}",
              "spacing": "Small"
            },
            {
              "type": "Container",
              "$when": "${$host.widgetSize == \"medium\"}",
              "items": [
                { "type": "TextBlock", "text": "${agentLines}", "wrap": true }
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
        var payload = new Dictionary<string, string>
        {
            ["headline"] = snapshot.Headline ?? "Usage HUD",
            ["cursor"] = snapshot.Cursor.Summary,
            ["copilot"] = snapshot.Copilot.Summary,
            ["claude"] = snapshot.Claude.Summary,
            ["agentsSummary"] = AgentsSummary(snapshot),
            ["agentLines"] = AgentLines(snapshot, now)
        };

        return JsonSerializer.Serialize(payload);
    }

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
