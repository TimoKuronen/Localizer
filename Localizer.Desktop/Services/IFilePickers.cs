namespace Localizer.Desktop.Services;

/// <summary>
/// Operating system file and folder pickers. Each returns null when the user cancels.
/// </summary>
public interface IFilePickers
{
    Task<string?> PickOpenCatalogPathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickSourceStringsPathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickComparisonSourcePathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickSaveCatalogPathAsync(
        string? suggestedFileName,
        CancellationToken cancellationToken = default);

    Task<string?> PickExportDirectoryAsync(CancellationToken cancellationToken = default);

    Task<string?> PickPreviewDirectoryAsync(CancellationToken cancellationToken = default);

    Task<string?> PickProjectDirectoryAsync(CancellationToken cancellationToken = default);
}
