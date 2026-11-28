using System.Diagnostics;

namespace Hud.Core;

public interface ISecretStore
{
    Task<string?> GetAsync(string name, CancellationToken cancellationToken);
    Task SetAsync(string name, string value, CancellationToken cancellationToken);
    Task DeleteAsync(string name, CancellationToken cancellationToken);
}

public sealed class MemorySecretStore : ISecretStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(_values.TryGetValue(name, out var value) ? value : null);

    public Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        _values[name] = value;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        _values.Remove(name);
        return Task.CompletedTask;
    }
}

public sealed record CommandResult(int ExitCode, string StandardOutput, string StandardError);

public interface ICommandRunner
{
    Task<CommandResult> RunAsync(string fileName, IReadOnlyList<string> args, CancellationToken cancellationToken);
}

public sealed class SystemCommandRunner : ICommandRunner
{
    public async Task<CommandResult> RunAsync(string fileName, IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = fileName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return new CommandResult(process.ExitCode, stdout, stderr);
    }
}

public static class SecretNames
{
    public const string CursorAccess = "cursor.access";
    public const string CursorRefresh = "cursor.refresh";
    public const string CursorApiKey = "cursor.apiKey";
    public const string GitHubToken = "github.token";
}

public sealed class MacKeychainSecretStore : ISecretStore
{
    public const string Service = "UsageHUD";
    private readonly ICommandRunner _commands;

    public MacKeychainSecretStore(ICommandRunner commands)
    {
        _commands = commands;
    }

    public async Task<string?> GetAsync(string name, CancellationToken cancellationToken)
    {
        var result = await _commands.RunAsync(
            "security",
            new[] { "find-generic-password", "-s", Service, "-a", name, "-w" },
            cancellationToken);
        if (result.ExitCode != 0)
        {
            return null;
        }

        var value = result.StandardOutput.Trim();
        return value.Length == 0 ? null : value;
    }

    public async Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        var result = await _commands.RunAsync(
            "security",
            new[] { "add-generic-password", "-U", "-s", Service, "-a", name, "-w", value },
            cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException("Could not save the secret to the macOS Keychain.");
        }
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        await _commands.RunAsync(
            "security",
            new[] { "delete-generic-password", "-s", Service, "-a", name },
            cancellationToken);
    }
}

public interface ITextFiles
{
    string? Read(string path);
}

public sealed class PhysicalTextFiles : ITextFiles
{
    public string? Read(string path) => File.Exists(path) ? File.ReadAllText(path) : null;
}

public sealed class MemoryTextFiles : ITextFiles
{
    private readonly Dictionary<string, string> _files;

    public MemoryTextFiles(Dictionary<string, string> files)
    {
        _files = files;
    }

    public string? Read(string path) => _files.TryGetValue(path, out var text) ? text : null;
}
