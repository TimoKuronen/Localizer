using Localizer.Core.Catalogs;

namespace Localizer.Application.UseCases;

/// <summary>
/// Applies the rows of one import to a catalog and can undo all of them, so an import that fails
/// on a later row leaves the catalog as it was.
/// </summary>
internal sealed class CatalogMerge(Catalog catalog)
{
    private readonly Stack<Action> _undo = new();

    public int AddedCount { get; private set; }

    public int UpdatedCount { get; private set; }

    public void Add(CatalogEntry entry)
    {
        catalog.AddEntry(entry);
        _undo.Push(() => catalog.RemoveEntry(entry.Key));
        AddedCount++;
    }

    public void Replace(CatalogEntry existing, CatalogEntry merged)
    {
        catalog.ReplaceEntry(merged);
        _undo.Push(() => catalog.ReplaceEntry(existing));
        UpdatedCount++;
    }

    public void RollBack()
    {
        while (_undo.TryPop(out var undo))
        {
            undo();
        }
    }
}
