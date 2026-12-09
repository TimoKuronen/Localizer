using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;

namespace Localizer.Desktop.Tests.Fakes;

internal sealed class InMemoryCatalogStore : ICatalogStore
{
    private readonly Dictionary<string, Catalog> _catalogs = new(StringComparer.Ordinal);

    public List<string> SavedPaths { get; } = [];

    public void Put(string path, Catalog catalog) => _catalogs[path] = catalog;

    /// <summary>
    /// When set, loads wait for it, so a test can hold an open operation in flight.
    /// </summary>
    public TaskCompletionSource? LoadGate { get; set; }

    public async Task<Catalog> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        if (LoadGate is not null)
        {
            await LoadGate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        return _catalogs.TryGetValue(path, out var catalog)
            ? catalog
            : throw new FileNotFoundException("No catalog at path.", path);
    }

    public Task SaveAsync(string path, Catalog catalog, CancellationToken cancellationToken = default)
    {
        _catalogs[path] = catalog;
        SavedPaths.Add(path);
        return Task.CompletedTask;
    }
}
