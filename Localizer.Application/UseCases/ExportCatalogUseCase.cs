using Localizer.Application.Export;
using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;
using Localizer.Core.Validation;

namespace Localizer.Application.UseCases;

public sealed record ExportCatalogOutcome
{
    public required UseCaseResult Result { get; init; }

    public required ValidationResult Validation { get; init; }

    public required IReadOnlyList<string> WrittenFiles { get; init; }
}

public sealed class ExportCatalogUseCase
{
    private readonly ICatalogExporter _exporter;

    public ExportCatalogUseCase(ICatalogExporter exporter)
    {
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
    }

    public async Task<ExportCatalogOutcome> ExecuteAsync(
        Catalog catalog,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        var validation = ExportValidationPolicy.Evaluate(catalog);
        if (validation.HasBlockingErrors)
        {
            return new ExportCatalogOutcome
            {
                Result = UseCaseResult.Failure(UseCaseErrorCodes.ValidationBlocked, "Export is blocked until all required locales are approved and error-free."),
                Validation = validation,
                WrittenFiles = []
            };
        }

        try
        {
            var writtenFiles = await _exporter
                .ExportAsync(outputDirectory, ApprovedLocaleTexts.From(catalog), cancellationToken)
                .ConfigureAwait(false);

            return new ExportCatalogOutcome
            {
                Result = UseCaseResult.Success(),
                Validation = validation,
                WrittenFiles = writtenFiles
            };
        }
        catch (CatalogPersistenceException exception)
        {
            return new ExportCatalogOutcome
            {
                Result = UseCaseResult.Failure(exception.Code, exception.Message),
                Validation = validation,
                WrittenFiles = []
            };
        }
        catch (ArgumentException exception)
        {
            return new ExportCatalogOutcome
            {
                Result = UseCaseResult.Failure(UseCaseErrorCodes.InvalidArgument, exception.Message),
                Validation = validation,
                WrittenFiles = []
            };
        }
    }
}
