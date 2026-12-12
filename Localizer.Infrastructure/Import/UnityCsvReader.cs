using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Infrastructure.Files;

namespace Localizer.Infrastructure.Import;

public sealed class UnityCsvReader : IStringTableCsvReader
{
    public async Task<StringTableCsvDocument> ReadAsync(
        string path,
        string sourceLocale,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceLocale);

        try
        {
            var csvText = await StrictTextFile.ReadAllTextAsync(path, "Unity CSV", cancellationToken).ConfigureAwait(false);
            return UnityCsvParser.Parse(csvText, sourceLocale);
        }
        catch (CatalogPersistenceException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Failed to read Unity CSV file '{path}'.",
                exception);
        }
    }
}
