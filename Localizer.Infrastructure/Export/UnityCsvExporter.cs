using System.Text;
using Localizer.Application.Export;
using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Infrastructure.Files;
using Localizer.Infrastructure.Import;

namespace Localizer.Infrastructure.Export;

public sealed class UnityCsvExporter : IStringTableCsvExporter
{
    public async Task ExportAsync(
        string path,
        Catalog catalog,
        IReadOnlyList<LocaleTexts> approvedTexts,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(approvedTexts);

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Unity CSV path '{path}' does not include a directory.");
        }

        var textsByLocale = approvedTexts.ToDictionary(
            texts => texts.Locale,
            texts => texts.Texts.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
        var builder = new StringBuilder();
        var headers = new List<string> { "Key", "Id", UnityCsvParser.FormatHeader(catalog.SourceLocale.Value, isSourceLocale: true) };
        headers.AddRange(catalog.RequiredLocales.Select(locale => UnityCsvParser.FormatHeader(locale.Value, isSourceLocale: false)));

        AppendRecord(builder, headers);

        foreach (var entry in catalog.Entries.Values.OrderBy(entry => entry.Key.Value, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fields = new List<string>
            {
                entry.Key.Value,
                entry.ExternalIds.Values.GetValueOrDefault(UnityCsvBridgeConstants.ExternalIdNamespace) ?? string.Empty,
                entry.SourceText
            };

            foreach (var locale in catalog.RequiredLocales)
            {
                fields.Add(
                    textsByLocale.TryGetValue(locale, out var texts) && texts.TryGetValue(entry.Key.Value, out var text)
                        ? text
                        : string.Empty);
            }

            AppendRecord(builder, fields);
        }

        try
        {
            await SafeFileWriter.WriteTextAsync(path, builder.ToString(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.IoFailed,
                $"Failed to export Unity CSV file '{path}'.",
                exception);
        }
    }

    private static void AppendRecord(StringBuilder builder, IEnumerable<string> fields) =>
        builder.AppendJoin(',', fields.Select(UnityCsvParser.EscapeField)).Append('\n');
}
