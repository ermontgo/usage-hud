namespace Hud.Core;

public static class PollSchedule
{
    public static readonly TimeSpan Usage = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan Claude = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan AgentsActive = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan AgentsIdle = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan DoneHeadline = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan RecentCompleted = TimeSpan.FromHours(12);
    public static readonly TimeSpan TokenRefreshSkew = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan LoginTimeout = TimeSpan.FromMinutes(10);
}
