using System.Net;
using System.Text;
using System.Text.Json;
using Hud.Core;

namespace Hud.Worker;

public sealed class LocalApi : IAsyncDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HudSession _session;
    private readonly string _token;
    private readonly HttpListener _listener = new();

    public LocalApi(HudSession session, string token, int port)
    {
        _session = session;
        _token = token;
        Port = port;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
    }

    public int Port { get; }

    public static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        _listener.Start();
        return Task.Run(() => AcceptAsync(cancellationToken), cancellationToken);
    }

    private async Task AcceptAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (HttpListenerException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(context), cancellationToken);
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        try
        {
            if (!Authorized(context.Request))
            {
                await WriteAsync(context.Response, 401, new { error = "Unauthorized" });
                return;
            }

            var path = context.Request.Url?.AbsolutePath ?? "/";
            var method = context.Request.HttpMethod;
            if (method == "GET" && path == "/health")
            {
                await WriteAsync(context.Response, 200, new { ok = true });
                return;
            }

            if (method == "GET" && path == "/snapshot")
            {
                await WriteAsync(context.Response, 200, _session.Current);
                return;
            }

            if (method == "GET" && path == "/status")
            {
                await WriteAsync(context.Response, 200, await _session.StatusAsync(CancellationToken.None));
                return;
            }

            if (method == "POST" && path == "/cursor/login")
            {
                var start = await _session.StartCursorLoginAsync(CancellationToken.None);
                await WriteAsync(context.Response, 200, new { url = start.Url });
                return;
            }

            if (method == "PUT" && path == "/cursor/api-key")
            {
                var value = await ReadValueAsync(context.Request);
                await _session.SetCursorApiKeyAsync(value, CancellationToken.None);
                await WriteAsync(context.Response, 204, null);
                return;
            }

            if (method == "POST" && path == "/copilot/device")
            {
                try
                {
                    var start = await _session.StartCopilotDeviceAsync(CancellationToken.None);
                    await WriteAsync(context.Response, 200, new { userCode = start.UserCode, verificationUri = start.VerificationUri });
                }
                catch (InvalidOperationException exception)
                {
                    await WriteAsync(context.Response, 400, new { error = exception.Message });
                }

                return;
            }

            if (method == "PUT" && path == "/copilot/token")
            {
                var value = await ReadValueAsync(context.Request);
                await _session.SetGitHubTokenAsync(value, CancellationToken.None);
                await WriteAsync(context.Response, 204, null);
                return;
            }

            await WriteAsync(context.Response, 404, new { error = "Not found" });
        }
        catch (Exception)
        {
            try
            {
                await WriteAsync(context.Response, 500, new { error = "Request failed" });
            }
            catch (Exception)
            {
                // The client is already gone.
            }
        }
    }

    private bool Authorized(HttpListenerRequest request)
    {
        var header = request.Headers["Authorization"];
        return header == $"Bearer {_token}";
    }

    private static async Task<string?> ReadValueAsync(HttpListenerRequest request)
    {
        using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
        var body = await reader.ReadToEndAsync();
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        using var document = JsonDocument.Parse(body);
        return document.RootElement.TryGetProperty("value", out var value) ? value.GetString() : null;
    }

    private static async Task WriteAsync(HttpListenerResponse response, int status, object? payload)
    {
        response.StatusCode = status;
        if (payload is null)
        {
            response.Close();
            return;
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        response.ContentType = "application/json";
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    public ValueTask DisposeAsync()
    {
        _listener.Close();
        return ValueTask.CompletedTask;
    }
}
