using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hud.Core;

namespace Hud.Core.Tests;

public class ParserTests
{
    [Fact]
    public void Pkce_challenge_is_sha256_of_the_verifier_string()
    {
        const string verifier = "abc";
        var expected = Pkce.Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        Assert.Equal(expected, Pkce.ChallengeFor(verifier));
        Assert.DoesNotContain('+', Pkce.Create().Challenge);
        Assert.DoesNotContain('=', Pkce.Create().Challenge);
    }

    [Fact]
    public void Cursor_login_url_uses_cli_redirect_and_poll_stays_pending_on_404()
    {
        var start = CursorAuth.Begin(DateTimeOffset.Parse("2026-11-27T00:00:00Z"));
        Assert.Contains("redirectTarget=cli", start.Url);
        Assert.Contains("mode=login", start.Url);
        Assert.Contains(start.Uuid, CursorAuth.PollAddress(start));
        Assert.Equal(CursorPollKind.Pending, CursorAuth.ParsePoll(404, "").Kind);
    }

    [Fact]
    public void Cursor_refresh_keeps_the_current_refresh_token_when_the_response_omits_one()
    {
        var parsed = CursorAuth.ParseRefresh(200, """{"access_token":"new","shouldLogout":false}""", "keep");
        Assert.Equal("new", parsed.Tokens!.AccessToken);
        Assert.Equal("keep", parsed.Tokens.RefreshToken);

        var signedOut = CursorAuth.ParseRefresh(200, """{"access_token":"","shouldLogout":true}""", "keep");
        Assert.True(signedOut.SignedOut);
    }

    [Fact]
    public void Cursor_usage_reads_included_percent_and_reset()
    {
        var meter = CursorUsage.Parse("""
            {
              "billingCycleEnd": "1771077734000",
              "planUsage": { "totalPercentUsed": 15.48 },
              "displayMessage": "You've used 15% of your usage limit"
            }
            """);

        Assert.Equal(15.48, meter.PercentUsed);
        Assert.Equal("15.5%", meter.Summary);
        Assert.Equal(Freshness.Live, meter.Freshness);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1771077734000), meter.ResetsAt);
    }

    [Fact]
    public void Cursor_usage_uses_included_spend_when_the_percent_field_is_omitted()
    {
        var meter = CursorUsage.Parse("""
            {
              "billingCycleEnd": "1771077734000",
              "planUsage": { "includedSpend": 10000, "limit": 40000, "totalPercentUsed": 4 }
            }
            """);

        Assert.Equal(25, meter.PercentUsed);
        Assert.Equal("25%", meter.Summary);
        Assert.Equal(Freshness.Live, meter.Freshness);
    }

    [Fact]
    public void Cursor_usage_treats_an_omitted_zero_allowance_as_empty()
    {
        var meter = CursorUsage.Parse("""{"planUsage":{"limit":40000}}""");
        Assert.Equal(0, meter.PercentUsed);
        Assert.Equal(Freshness.Live, meter.Freshness);
    }

    [Fact]
    public void Cursor_usage_reads_the_summary_plan_when_the_dashboard_shape_is_nested()
    {
        var meter = CursorUsage.Parse("""
            {"individualUsage":{"plan":{"autoPercentUsed":12,"apiPercentUsed":40}}}
            """);
        Assert.Equal(40, meter.PercentUsed);
        Assert.Contains("user_123", CursorUsage.SessionCookie(TokenWithSubject("auth0|user_123")));
    }

    [Fact]
    public void Cursor_usage_does_not_invent_a_percent_when_plan_usage_is_missing()
    {
        var meter = CursorUsage.Parse("""{"billingCycleEnd":"1771077734000"}""");
        Assert.Null(meter.PercentUsed);
        Assert.Equal(Freshness.Error, meter.Freshness);
    }

    [Fact]
    public void Agents_keep_active_and_recent_idle_and_hide_archived()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var cards = AgentClassifier.Classify(
            """
            {
              "items": [
                { "id": "run", "name": "Billing", "status": "ACTIVE", "updatedAt": "2026-11-27T11:00:00Z", "url": "https://cursor.com/agents/run" },
                { "id": "done", "name": "Docs", "status": "IDLE", "updatedAt": "2026-11-27T10:00:00Z" },
                { "id": "old", "name": "Old", "status": "IDLE", "updatedAt": "2026-11-20T10:00:00Z" },
                { "id": "gone", "name": "Gone", "status": "ARCHIVED", "updatedAt": "2026-11-27T11:30:00Z" }
              ]
            }
            """,
            now);

        Assert.Equal(new[] { "run", "done" }, cards.Select(card => card.Id).ToArray());
        Assert.Equal(AgentState.Running, cards[0].State);
        Assert.Equal(AgentState.Completed, cards[1].State);
    }

    [Fact]
    public void Done_headline_lasts_eight_seconds_after_an_agent_finishes()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var running = new AgentCard("run", "Billing", AgentState.Running, now, null);
        var done = running with { State = AgentState.Completed, UpdatedAt = now };
        var attention = AgentAttention.Next(new[] { running }, new[] { done }, now, AgentAttention.None);
        Assert.Equal("Done: Billing", attention.Visible(now.AddSeconds(7)));
        Assert.Null(attention.Visible(now.AddSeconds(8)));
    }

    [Fact]
    public void Copilot_percent_uses_one_shared_allowance()
    {
        var meter = CopilotUsage.Parse(200, """
            {
              "usageItems": [
                { "sku": "Copilot Premium Request", "grossQuantity": 10, "limit": 300 },
                { "sku": "Copilot Premium Request", "model": "gpt-5", "grossQuantity": 20, "limit": 300 }
              ]
            }
            """);
        Assert.Equal(10, meter.PercentUsed);
        Assert.Equal("10%", meter.Summary);
    }

    [Fact]
    public void Copilot_org_billing_is_not_a_fake_percent()
    {
        var missing = CopilotUsage.Parse(404, "");
        Assert.Equal("Org plan", missing.Summary);
        Assert.Null(missing.PercentUsed);

        var message = CopilotUsage.Parse(403, """{"message":"usage is not included for enterprise-managed licenses"}""");
        Assert.Equal("Org plan", message.Summary);
    }

    [Fact]
    public void Claude_compact_meter_uses_the_tighter_window()
    {
        var meter = ClaudeUsage.Parse("""
            {
              "five_hour": { "utilization": 25, "resets_at": "2026-11-27T15:00:00Z" },
              "seven_day": { "utilization": 40, "resets_at": "2026-12-01T00:00:00Z" },
              "seven_day_opus": { "utilization": 80, "resets_at": "2026-12-01T00:00:00Z" }
            }
            """);
        Assert.Equal(40, meter.PercentUsed);
        Assert.Equal(3, meter.Windows.Count);
        Assert.Contains(meter.Windows, window => window.Name == "Opus week");
    }

    [Fact]
    public void Claude_api_key_and_expired_session_have_no_plan_percent()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var apiKey = ClaudeCredentials.Parse("""{"primaryApiKey":"sk-ant"}""", null, now);
        Assert.Equal("API key", ClaudeUsage.FromCredential(apiKey).Summary);

        var expired = ClaudeCredentials.Parse(
            """{"claudeAiOauth":{"accessToken":"secret-token","expiresAt":1}}""",
            null,
            now);
        Assert.Equal(ClaudeCredentialKind.Expired, expired.Kind);
        Assert.Null(expired.AccessToken);
        Assert.Equal("Stale", ClaudeUsage.FromCredential(expired).Summary);
    }

    [Fact]
    public void Adaptive_card_exposes_three_meters_and_a_medium_agent_list()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var snapshot = new Snapshot(
            now,
            new UsageMeter(46, "46%", Freshness.Live, null, null, Array.Empty<UsageWindow>()),
            new UsageMeter(null, "Org plan", Freshness.Live, null, null, Array.Empty<UsageWindow>()),
            new UsageMeter(40, "40%", Freshness.Live, null, null, Array.Empty<UsageWindow>()),
            new[] { new AgentCard("run", "Billing", AgentState.Running, now.AddMinutes(-3), null) },
            "Done: Docs");

        var template = AdaptiveCardBuilder.Template();
        Assert.Contains("${cursor}", template);
        Assert.Contains("${copilot}", template);
        Assert.Contains("${claude}", template);
        Assert.Contains("medium", template);
        Assert.Contains("openSettings", template);

        var data = AdaptiveCardBuilder.Data(snapshot, now);
        Assert.Contains("\"cursor\":\"46%\"", data);
        Assert.Contains("\"cursorOn\":true", data);
        Assert.Contains("$when", template);
        Assert.Contains("\"copilot\":\"Org plan\"", data);
        Assert.Contains("\"headline\":\"Done: Docs\"", data);
        Assert.Contains("cursorDetailOn", data);
        Assert.Contains("\"cursorDetailOn\":false", data);
        Assert.Contains("Running", data);
        Assert.Contains("Billing", data);
        Assert.Contains("3m", data);
    }

    [Fact]
    public void Snapshot_json_uses_status_names_the_mac_app_can_read()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var snapshot = new Snapshot(
            now,
            new UsageMeter(46, "46%", Freshness.Live, null, null, Array.Empty<UsageWindow>()),
            UsageMeter.Missing("Sign in"),
            UsageMeter.Missing("Sign in"),
            new[] { new AgentCard("run", "Billing", AgentState.Running, now, null) },
            null);

        var json = JsonSerializer.Serialize(snapshot, HudJson.Options);
        Assert.Contains("\"freshness\":\"Live\"", json);
        Assert.Contains("\"state\":\"Running\"", json);
        Assert.DoesNotContain("\"freshness\":0", json);
        Assert.False(UsageMeter.Unconfigured().Configured);
    }

    private static string TokenWithSubject(string subject)
    {
        var header = Pkce.Base64Url(Encoding.UTF8.GetBytes("""{"alg":"none"}"""));
        var payload = Pkce.Base64Url(Encoding.UTF8.GetBytes($"{{\"sub\":\"{subject}\"}}"));
        return $"{header}.{payload}.sig";
    }
}
