using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Core.Identity;

namespace Localizer.Infrastructure.Import;

internal static partial class UnityCsvParser
{
    private const string KeyColumn = "Key";
    private const string IdColumn = "Id";

    public static StringTableCsvDocument Parse(string csvText, string expectedSourceLocale)
    {
        ArgumentNullException.ThrowIfNull(csvText);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSourceLocale);

        var rows = ParseRecords(csvText);
        if (rows.Count == 0)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                "Unity CSV document is empty.");
        }

        var headers = rows[0];
        if (headers.Count < 3
            || !string.Equals(headers[0], KeyColumn, StringComparison.Ordinal)
            || !string.Equals(headers[1], IdColumn, StringComparison.Ordinal))
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                "Unity CSV must start with Key,Id columns.");
        }

        var localeColumns = new List<(int Index, string LocaleCode)>();
        for (var index = 2; index < headers.Count; index++)
        {
            if (!TryParseLocaleHeader(headers[index], out var localeCode))
            {
                throw new CatalogPersistenceException(
                    CatalogPersistenceErrorCodes.Malformed,
                    $"Unity CSV header '{headers[index]}' is not a recognized locale column.");
            }

            localeColumns.Add((index, localeCode));
        }

        var sourceColumns = localeColumns
            .Where(column =>
                string.Equals(column.LocaleCode, expectedSourceLocale, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (sourceColumns.Count == 0)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                $"Unity CSV must contain a source locale column matching '{expectedSourceLocale}'.");
        }

        if (sourceColumns.Count > 1)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                $"Unity CSV contains duplicate source locale columns for '{expectedSourceLocale}'.");
        }

        var sourceLocale = sourceColumns[0].LocaleCode;
        var targetLocales = localeColumns
            .Where(column =>
                !string.Equals(column.LocaleCode, expectedSourceLocale, StringComparison.OrdinalIgnoreCase))
            .Select(column => column.LocaleCode)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var sourceIndex = sourceColumns[0].Index;
        var parsedRows = new List<StringTableCsvRow>();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        for (var rowIndex = 1; rowIndex < rows.Count; rowIndex++)
        {
            var fields = rows[rowIndex];
            if (fields.Count == 0 || fields.All(string.IsNullOrEmpty))
            {
                continue;
            }

            // A comma in unquoted text shifts the following fields, so a different count means damaged text.
            if (fields.Count != headers.Count)
            {
                throw MalformedRow(
                    rowIndex + 1,
                    $"has {fields.Count} fields where the header has {headers.Count}. Text that contains a comma must be quoted.");
            }

            var key = fields[0].Trim();
            if (string.IsNullOrEmpty(key))
            {
                throw MalformedRow(rowIndex + 1, "is missing a key.");
            }

            if (!EntryKey.TryCreate(key, out _, out var keyError))
            {
                throw MalformedRow(rowIndex + 1, $"has the invalid key '{key}'. {keyError!.Message}");
            }

            if (!seenKeys.Add(key))
            {
                throw new CatalogPersistenceException(
                    CatalogPersistenceErrorCodes.Malformed,
                    $"Unity CSV contains duplicate key '{key}'.");
            }

            parsedRows.Add(new StringTableCsvRow
            {
                Key = key,
                ExternalId = fields[1].Trim(),
                SourceText = fields[sourceIndex]
            });
        }

        parsedRows.Sort((left, right) => string.Compare(left.Key, right.Key, StringComparison.Ordinal));

        return new StringTableCsvDocument
        {
            ExternalIdNamespace = UnityCsvBridgeConstants.ExternalIdNamespace,
            SourceLocale = sourceLocale,
            TargetLocales = targetLocales,
            Rows = parsedRows
        };
    }

    public static string FormatHeader(string localeCode, bool isSourceLocale)
    {
        _ = isSourceLocale;
        var languageCode = localeCode.Split('-')[0];
        var displayName = LanguageDisplayNames.TryGetValue(languageCode, out var known)
            ? known
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(languageCode);
        return $"{displayName}({localeCode})";
    }

    private static readonly Dictionary<string, string> LanguageDisplayNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = "English",
            ["es"] = "Spanish",
            ["fi"] = "Finnish",
            ["fr"] = "French",
            ["de"] = "German",
            ["it"] = "Italian",
            ["pt"] = "Portuguese",
            ["ja"] = "Japanese",
            ["ko"] = "Korean",
            ["zh"] = "Chinese"
        };

    private static bool TryParseLocaleHeader(string header, out string localeCode)
    {
        localeCode = string.Empty;

        var match = LocaleHeaderPattern().Match(header.Trim());
        if (!match.Success)
        {
            return false;
        }

        if (!Locale.TryCreate(match.Groups["code"].Value, out var locale, out _))
        {
            return false;
        }

        localeCode = locale!.Value;
        return true;
    }

    private static CatalogPersistenceException MalformedRow(int rowNumber, string problem) =>
        new(CatalogPersistenceErrorCodes.Malformed, $"Unity CSV row {rowNumber} {problem}");

    internal static List<List<string>> ParseRecords(string csvText)
    {
        var records = new List<List<string>>();
        var currentRecord = new List<string>();
        var currentField = new StringBuilder();
        var inQuotes = false;
        var quoteClosed = false;

        for (var index = 0; index < csvText.Length; index++)
        {
            var character = csvText[index];

            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < csvText.Length && csvText[index + 1] == '"')
                    {
                        currentField.Append('"');
                        index++;
                    }
                    else
                    {
                        inQuotes = false;
                        quoteClosed = true;
                    }
                }
                else
                {
                    currentField.Append(character);
                }

                continue;
            }

            switch (character)
            {
                case '"' when currentField.Length == 0 && !quoteClosed:
                    inQuotes = true;
                    break;
                case '"':
                    throw MalformedRow(records.Count + 1, "has a quote inside a field that is not quoted correctly.");
                case ',':
                    currentRecord.Add(currentField.ToString());
                    currentField.Clear();
                    quoteClosed = false;
                    break;
                case '\r':
                    break;
                case '\n':
                    currentRecord.Add(currentField.ToString());
                    currentField.Clear();
                    quoteClosed = false;
                    records.Add(currentRecord);
                    currentRecord = [];
                    break;
                default:
                    if (quoteClosed)
                    {
                        throw MalformedRow(records.Count + 1, "has text after a closing quote.");
                    }

                    currentField.Append(character);
                    break;
            }
        }

        if (inQuotes)
        {
            throw MalformedRow(records.Count + 1, "has a quoted field that is never closed.");
        }

        if (currentField.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(currentField.ToString());
            records.Add(currentRecord);
        }

        return records;
    }

    internal static string EscapeField(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }

    [GeneratedRegex(@"^(?<name>.+)\((?<code>[^()]+)\)$", RegexOptions.CultureInvariant)]
    private static partial Regex LocaleHeaderPattern();
}
