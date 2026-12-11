namespace ArabicDiraco.Application.Interfaces;

/// <summary>
/// Abstraction for retrieving secrets from environment variables, secure key vaults,
/// or external secret managers (AWS Secrets Manager, Azure Key Vault, GCP Secret Manager).
/// </summary>
public interface ISecretProvider
{
    Task<string?> GetSecretAsync(string secretName, CancellationToken ct = default);
    Task<T?> GetSecretAsync<T>(string secretName, CancellationToken ct = default);
}
