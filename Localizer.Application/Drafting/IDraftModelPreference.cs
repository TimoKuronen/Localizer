namespace Localizer.Application.Drafting;

/// <summary>
/// Persisted model choice for drafting. A null model means the provider decides, which
/// succeeds only when a single model is available. Both operations throw
/// <see cref="Persistence.SettingsStoreException"/> when the settings cannot be read or written.
/// </summary>
public interface IDraftModelPreference
{
    Task<string?> GetAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(string? modelName, CancellationToken cancellationToken = default);
}
