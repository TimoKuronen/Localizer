namespace Localizer.Application.Export;

/// <summary>
/// Writes the prepared texts of each locale as production files.
/// </summary>
public interface ICatalogExporter
{
    Task<IReadOnlyList<string>> ExportAsync(
        string outputDirectory,
        IReadOnlyList<LocaleTexts> files,
        CancellationToken cancellationToken = default);
}
