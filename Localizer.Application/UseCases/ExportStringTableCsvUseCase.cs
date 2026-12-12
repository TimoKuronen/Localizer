using Localizer.Application.Export;
using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;

namespace Localizer.Application.UseCases;

public sealed record ExportStringTableCsvOutcome
{
    public required UseCaseResult Result { get; init; }

    public string? WrittenFilePath { get; init; }
}

public sealed class ExportStringTableCsvUseCase
{
    private readonly IStringTableCsvExporter _exporter;

    public ExportStringTableCsvUseCase(IStringTableCsvExporter exporter)
    {
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
    }

    public async Task<ExportStringTableCsvOutcome> ExecuteAsync(
        Catalog catalog,
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            await _exporter.ExportAsync(path, catalog, ApprovedLocaleTexts.From(catalog), cancellationToken).ConfigureAwait(false);
            return new ExportStringTableCsvOutcome
            {
                Result = UseCaseResult.Success(),
                WrittenFilePath = path
            };
        }
        catch (CatalogPersistenceException exception)
        {
            return new ExportStringTableCsvOutcome
            {
                Result = UseCaseResult.Failure(exception.Code, exception.Message)
            };
        }
    }
}
