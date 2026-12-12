using Localizer.Application.Export;

namespace Localizer.Infrastructure.Export;

public sealed class CompactLocaleJsonExporter : ICatalogExporter
{
    public Task<IReadOnlyList<string>> ExportAsync(
        string outputDirectory,
        IReadOnlyList<LocaleTexts> files,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(files);

        return LocaleJsonFileWriter.WriteFilesAsync(
            outputDirectory,
            files.Select(file => (file.Locale, (IEnumerable<KeyValuePair<string, string>>)file.Texts)),
            cancellationToken);
    }
}
