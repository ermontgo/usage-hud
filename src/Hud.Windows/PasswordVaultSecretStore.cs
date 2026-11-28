using Hud.Core;
using global::Windows.Security.Credentials;

namespace Hud.Windows;

public sealed class PasswordVaultSecretStore : ISecretStore
{
    private const string Resource = "UsageHUD";

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            var credential = new PasswordVault().Retrieve(Resource, name);
            credential.RetrievePassword();
            return Task.FromResult<string?>(credential.Password);
        }
        catch (Exception)
        {
            return Task.FromResult<string?>(null);
        }
    }

    public Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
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
