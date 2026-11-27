using System.Text.Json;
using Hud.Core;

namespace Hud.Worker;

public static class Program
{
    public static async Task Main()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var support = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "UsageHUD");
        Directory.CreateDirectory(support);

        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var session = new HudSession(
            http,
            new MacKeychainSecretStore(new SystemCommandRunner()),
            new PhysicalTextFiles(),
            new SystemCommandRunner(),
            home,
            Environment.GetEnvironmentVariable("USAGEHUD_GITHUB_CLIENT_ID"),
            Environment.GetEnvironmentVariable("USAGEHUD_GITHUB_CLIENT_SECRET"));
        session.Start();

        var token = Pkce.Base64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var port = LocalApi.FreePort();
        var endpoint = new { port, token };
        var endpointPath = Path.Combine(support, "worker.json");
        await File.WriteAllTextAsync(endpointPath, JsonSerializer.Serialize(endpoint));
        TryRestrict(endpointPath);

        await using var api = new LocalApi(session, token, port);
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stop.Cancel();
        };

        var run = api.RunAsync(stop.Token);
        Console.WriteLine($"Usage HUD worker listening on 127.0.0.1:{port}");
        try
        {
            await Task.Delay(Timeout.Infinite, stop.Token);
        }
        catch (OperationCanceledException)
        {
            // Shut down.
        }

        await api.DisposeAsync();
        await session.DisposeAsync();
        try
        {
            await run;
        }
        catch (OperationCanceledException)
        {
            // The accept loop ended with the listener.
        }
    }

    private static void TryRestrict(string path)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }
        catch (Exception)
        {
            // The file still sits in the user profile.
        }
    }
}
