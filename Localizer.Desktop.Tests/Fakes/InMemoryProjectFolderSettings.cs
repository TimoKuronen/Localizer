using Localizer.Application.Persistence;
using Localizer.Application.Project;

namespace Localizer.Desktop.Tests.Fakes;

internal sealed class InMemoryProjectFolderSettings : IProjectFolderSettingsStore
{
    private readonly Dictionary<string, ProjectFolderBinding> _bindings = new(StringComparer.Ordinal);

    /// <summary>
    /// When set, every read and write fails with this message.
    /// </summary>
    public string? FailureMessage { get; set; }

    public void Put(ProjectFolderBinding binding) => _bindings[binding.CatalogId] = binding;

    public Task<ProjectFolderBinding?> GetAsync(
        string catalogId,
        CancellationToken cancellationToken = default) =>
        FailureMessage is null
            ? Task.FromResult(_bindings.GetValueOrDefault(catalogId))
            : Task.FromException<ProjectFolderBinding?>(new SettingsStoreException(FailureMessage));

    public Task SaveAsync(ProjectFolderBinding binding, CancellationToken cancellationToken = default)
    {
        if (FailureMessage is not null)
        {
            return Task.FromException(new SettingsStoreException(FailureMessage));
        }

        _bindings[binding.CatalogId] = binding;
        return Task.CompletedTask;
    }
}
