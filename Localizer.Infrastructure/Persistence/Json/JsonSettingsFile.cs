using System.Text.Json;
using Localizer.Application.Persistence;
using Localizer.Infrastructure.Files;

namespace Localizer.Infrastructure.Persistence.Json;

/// <summary>
/// Reads and replaces one JSON settings file. Every failure except cancellation surfaces as
/// <see cref="SettingsStoreException"/>.
/// </summary>
internal static class JsonSettingsFile
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        WriteIndented = true,
        NewLine = "\n"
    };

    /// <summary>
    /// The stored document, or null when the file does not exist.
    /// </summary>
    public static async Task<T?> ReadAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = await StrictTextFile
                .ReadAllTextAsync(path, $"Settings file '{path}'", cancellationToken)
                .ConfigureAwait(false);
            return JsonSerializer.Deserialize<T>(text, SerializerOptions);
        }
        catch (CatalogPersistenceException exception)
        {
            throw new SettingsStoreException(exception.Message, exception);
        }
        catch (JsonException exception)
        {
            throw new SettingsStoreException(
                $"Settings file '{path}' is damaged: {JsonErrorText.Describe(exception)}",
                exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SettingsStoreException($"Failed to read settings file '{path}'.", exception);
        }
    }

    public static async Task WriteAsync<T>(string path, T document, CancellationToken cancellationToken)
        where T : class
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new SettingsStoreException($"Settings path '{path}' does not include a directory.");
        }

        var json = JsonSerializer.Serialize(document, SerializerOptions) + "\n";
        try
        {
            await SafeFileWriter.WriteTextAsync(path, json, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SettingsStoreException($"Failed to write settings file '{path}'.", exception);
        }
    }
}
