namespace Hud.Core;

public static class TextFormat
{
    public static string Percent(double? value)
    {
        if (value is null)
        {
            return "—";
        }

        var rounded = Math.Round(value.Value, 1, MidpointRounding.AwayFromZero);
        if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
        {
            return $"{Math.Round(rounded):0}%";
        }

        return $"{rounded:0.0}%";
    }

    public static string Age(DateTimeOffset updatedAt, DateTimeOffset now)
    {
        var elapsed = now - updatedAt;
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        if (elapsed.TotalMinutes < 1)
        {
            return "just now";
        }

        if (elapsed.TotalHours < 1)
        {
            return $"{(int)elapsed.TotalMinutes}m";
        }

        if (elapsed.TotalDays < 2)
        {
            return $"{(int)elapsed.TotalHours}h";
        }

        return $"{(int)elapsed.TotalDays}d";
    }
}
