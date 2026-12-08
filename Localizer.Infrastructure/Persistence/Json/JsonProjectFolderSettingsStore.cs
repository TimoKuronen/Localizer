using Localizer.Application.Persistence;
using Localizer.Application.Project;

namespace Localizer.Infrastructure.Persistence.Json;

/// <summary>
/// Stores the project folder bindings of all catalogs in one file. A damaged file fails the save as
/// well as the read, because replacing it would lose the bindings of other catalogs.
/// </summary>
public sealed class JsonProjectFolderSettingsStore : IProjectFolderSettingsStore
{
    private readonly string _settingsPath;

    public JsonProjectFolderSettingsStore(string settingsPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        _settingsPath = settingsPath;
    }

    public async Task<ProjectFolderBinding?> GetAsync(
        string catalogId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);

        var settings = await LoadAllAsync(cancellationToken).ConfigureAwait(false);
        return settings.Bindings.FirstOrDefault(binding =>
            string.Equals(binding.CatalogId, catalogId, StringComparison.Ordinal));
    }

    public async Task SaveAsync(ProjectFolderBinding binding, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentException.ThrowIfNullOrWhiteSpace(binding.CatalogId);
        ArgumentException.ThrowIfNullOrWhiteSpace(binding.FolderPath);

        var settings = await LoadAllAsync(cancellationToken).ConfigureAwait(false);
        settings.Bindings.RemoveAll(existing =>
            string.Equals(existing.CatalogId, binding.CatalogId, StringComparison.Ordinal));
        settings.Bindings.Add(binding);
        settings.Bindings.Sort((left, right) =>
            string.Compare(left.CatalogId, right.CatalogId, StringComparison.Ordinal));

        await JsonSettingsFile.WriteAsync(_settingsPath, settings, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ProjectFolderSettingsDocument> LoadAllAsync(CancellationToken cancellationToken)
    {
        var settings = await JsonSettingsFile
            .ReadAsync<ProjectFolderSettingsDocument>(_settingsPath, cancellationToken)
            .ConfigureAwait(false) ?? new ProjectFolderSettingsDocument();

        // Nullable annotations are enforced for properties but not for list elements.
        if (settings.Bindings.Any(binding => binding is null))
        {
            throw new SettingsStoreException($"Settings file '{_settingsPath}' is damaged: it has a null binding.");
        }

        return settings;
    }

    private sealed class ProjectFolderSettingsDocument
    {
        public List<ProjectFolderBinding> Bindings { get; set; } = [];
    }
}
