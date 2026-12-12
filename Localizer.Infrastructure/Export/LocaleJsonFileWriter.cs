using System.Text;
using System.Text.Json;
using Localizer.Application.Persistence;
using Localizer.Core.Identity;
using Localizer.Infrastructure.Files;

namespace Localizer.Infrastructure.Export;

internal static class LocaleJsonFileWriter
{
    public static async Task<IReadOnlyList<string>> WriteFilesAsync(
        string outputDirectory,
        IEnumerable<(Locale Locale, IEnumerable<KeyValuePair<string, string>> Texts)> files,
        CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);

            var writtenFiles = new List<string>();
            foreach (var (locale, texts) in files.OrderBy(file => file.Locale.Value, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var path = Path.Combine(outputDirectory, $"{locale.Value}.json");
                await WriteFileAsync(path, texts, cancellationToken).ConfigureAwait(false);
                writtenFiles.Add(path);
            }

            return writtenFiles;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Failed to export catalog to '{outputDirectory}'.",
                exception);
        }
    }

    private static async Task WriteFileAsync(
        string path,
        IEnumerable<KeyValuePair<string, string>> texts,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Export path '{path}' does not include a directory.");
        }

        using var stream = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();

            foreach (var (key, text) in texts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.WriteString(key, text);
            }

            writer.WriteEndObject();
        }

        var json = Encoding.UTF8.GetString(stream.ToArray());
        if (!json.EndsWith('\n'))
        {
            json += '\n';
        }

        await SafeFileWriter.WriteTextAsync(path, json, cancellationToken).ConfigureAwait(false);
    }
}
