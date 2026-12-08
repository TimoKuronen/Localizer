namespace Localizer.Application.Project;

/// <summary>
/// Persisted project folder bindings. Both operations throw
/// <see cref="Persistence.SettingsStoreException"/> when the settings cannot be read or written.
/// </summary>
public interface IProjectFolderSettingsStore
{
    Task<ProjectFolderBinding?> GetAsync(string catalogId, CancellationToken cancellationToken = default);

    Task SaveAsync(ProjectFolderBinding binding, CancellationToken cancellationToken = default);
}
