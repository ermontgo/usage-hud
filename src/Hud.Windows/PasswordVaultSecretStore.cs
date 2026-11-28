using Hud.Core;
using global::Windows.Security.Credentials;

namespace Hud.Windows;

public sealed class PasswordVaultSecretStore : ISecretStore
{
    private const string Resource = "UsageHUD";
    private readonly object _gate = new();
    private readonly Dictionary<string, string?> _memory = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_memory.TryGetValue(name, out var cached))
            {
                return Task.FromResult(cached);
            }
        }

        string? value = null;
        try
        {
            var credential = new PasswordVault().Retrieve(Resource, name);
            credential.RetrievePassword();
            value = credential.Password;
        }
        catch (Exception)
        {
            value = null;
        }

        lock (_gate)
        {
            _memory[name] = value;
        }

        return Task.FromResult(value);
    }

    public Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _memory[name] = value;
        }

        var vault = new PasswordVault();
        try
        {
            vault.Remove(vault.Retrieve(Resource, name));
        }
        catch (Exception)
        {
            // The first save has nothing to replace.
        }

        vault.Add(new PasswordCredential(Resource, name, value));
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _memory[name] = null;
        }

        try
        {
            var vault = new PasswordVault();
            vault.Remove(vault.Retrieve(Resource, name));
        }
        catch (Exception)
        {
            // Already absent.
        }

        return Task.CompletedTask;
    }
}
