using System.Text.Json;
using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;
using Localizer.Infrastructure.Files;

namespace Localizer.Infrastructure.Persistence.Json;

public sealed class JsonCatalogStore : ICatalogStore
{
    private readonly CatalogJsonMapper _mapper = new();
    private readonly JsonSerializerOptions _serializerOptions = CatalogJsonSerializerOptions.Create();

    public async Task<Catalog> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            var text = await StrictTextFile.ReadAllTextAsync(path, "Catalog JSON", cancellationToken).ConfigureAwait(false);

            CatalogDocumentDto document;
            try
            {
                document = JsonSerializer.Deserialize<CatalogDocumentDto>(text, _serializerOptions)
                           ?? throw new CatalogPersistenceException(
                               CatalogPersistenceErrorCodes.Malformed,
                               "Catalog JSON document was empty.");
            }
            catch (JsonException exception)
            {
                throw new CatalogPersistenceException(
                    CatalogPersistenceErrorCodes.Malformed,
                    $"Catalog JSON document is malformed: {JsonErrorText.Describe(exception)}",
                    exception);
            }

            if (document.SchemaVersion == 0
                || string.IsNullOrWhiteSpace(document.CatalogId)
                || string.IsNullOrWhiteSpace(document.SourceLocale))
            {
                var fileName = Path.GetFileName(path);
                if (string.Equals(fileName, "project-folders.json", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("\"bindings\"", StringComparison.Ordinal))
                {
                    throw new CatalogPersistenceException(
                        CatalogPersistenceErrorCodes.Malformed,
                        $"'{fileName}' is Localizer project-folder settings, not a catalog. Use Save / Save As to create a catalog JSON (schemaVersion 1), then open that file.");
                }

                throw new CatalogPersistenceException(
                    CatalogPersistenceErrorCodes.Malformed,
                    $"'{fileName}' is not a Localizer catalog. Expected schemaVersion 1 with catalogId and sourceLocale. Save a catalog first, then open the saved .json file.");
            }

            return _mapper.ToDomain(document);
        }
        catch (CatalogPersistenceException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Failed to read catalog file '{path}'.",
                exception);
        }
    }

    public async Task SaveAsync(string path, Catalog catalog, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(catalog);

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Catalog path '{path}' does not include a directory.");
        }

        var document = _mapper.ToDocument(catalog);
        var json = JsonSerializer.Serialize(document, _serializerOptions);
        if (!json.EndsWith('\n'))
        {
            json += '\n';
        }

        try
        {
            await SafeFileWriter.WriteTextAsync(path, json, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Failed to save catalog file '{path}'.",
                exception);
        }
    }
}
