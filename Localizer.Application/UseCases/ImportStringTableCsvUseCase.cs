using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;
using Localizer.Core.Errors;

namespace Localizer.Application.UseCases;

public sealed record ImportStringTableCsvOutcome
{
    public required bool Succeeded { get; init; }

    public required MergeStringTableCsvImportOutcome MergeOutcome { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }
}

public sealed class ImportStringTableCsvUseCase
{
    private readonly IStringTableCsvReader _reader;
    private readonly MergeStringTableCsvImportUseCase _merge;

    public ImportStringTableCsvUseCase(IStringTableCsvReader reader, MergeStringTableCsvImportUseCase merge)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _merge = merge ?? throw new ArgumentNullException(nameof(merge));
    }

    public async Task<ImportStringTableCsvOutcome> ExecuteAsync(
        Catalog catalog,
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            var document = await _reader
                .ReadAsync(path, catalog.SourceLocale.Value, cancellationToken)
                .ConfigureAwait(false);
            var mergeOutcome = _merge.Execute(catalog, document);

            return new ImportStringTableCsvOutcome
            {
                Succeeded = mergeOutcome.Succeeded,
                MergeOutcome = mergeOutcome,
                ErrorCode = mergeOutcome.ErrorCode,
                ErrorMessage = mergeOutcome.ErrorMessage
            };
        }
        catch (CatalogPersistenceException exception)
        {
            return Failure(exception.Code, exception.Message);
        }
        catch (DomainValidationException exception)
        {
            return Failure(exception.Code, exception.Message);
        }
    }

    private static ImportStringTableCsvOutcome Failure(string code, string message) =>
        new()
        {
            Succeeded = false,
            MergeOutcome = new MergeStringTableCsvImportOutcome
            {
                Succeeded = false,
                AddedCount = 0,
                UpdatedCount = 0,
                UnchangedCount = 0
            },
            ErrorCode = code,
            ErrorMessage = message
        };
}
