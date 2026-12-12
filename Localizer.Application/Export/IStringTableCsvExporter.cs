using Localizer.Core.Catalogs;

namespace Localizer.Application.Export;

/// <summary>
/// Writes the catalog as a string table CSV; a translation cell holds its text from the prepared texts, or is empty.
/// </summary>
public interface IStringTableCsvExporter
{
    Task ExportAsync(
        string path,
        Catalog catalog,
        IReadOnlyList<LocaleTexts> approvedTexts,
        CancellationToken cancellationToken = default);
}
