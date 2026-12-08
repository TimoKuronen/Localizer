using System.Text;
using System.Text.Json;
using Localizer.Application.Persistence;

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
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            {
                throw new SettingsStoreException(
                    $"Settings file '{path}' must be UTF-8 without a byte order mark.");
            }

            return JsonSerializer.Deserialize<T>(bytes, SerializerOptions);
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
        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
        var tempPath = path + ".tmp";

        try
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken).ConfigureAwait(false);
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception exception)
        {
            TryDeleteFile(tempPath);
            if (exception is IOException or UnauthorizedAccessException)
            {
                throw new SettingsStoreException($"Failed to write settings file '{path}'.", exception);
            }

            throw;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original failure matters more than a leftover temporary file.
        }
    }
}
