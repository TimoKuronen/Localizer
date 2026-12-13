using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Localizer.Desktop.Services;

public sealed class AvaloniaFilePickers : IFilePickers
{
    private readonly DialogOwner _owner;
    private readonly PickerLocations _locations;

    public AvaloniaFilePickers(DialogOwner owner, PickerLocations locations)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
    }

    public async Task<string?> PickOpenCatalogPathAsync(CancellationToken cancellationToken = default)
    {
        var owner = _owner.Window;
        cancellationToken.ThrowIfCancellationRequested();

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open catalog",
            AllowMultiple = false,
            FileTypeFilter = [CatalogFileType],
            SuggestedStartLocation = await GetStartFolderAsync(owner, PickerKind.Catalog).ConfigureAwait(true)
        }).ConfigureAwait(true);

        return RememberFile(PickerKind.Catalog, files.Count == 0 ? null : files[0].TryGetLocalPath());
    }

    public async Task<string?> PickSourceStringsPathAsync(CancellationToken cancellationToken = default)
    {
        var owner = _owner.Window;
        cancellationToken.ThrowIfCancellationRequested();

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import source strings",
            AllowMultiple = false,
            FileTypeFilter = [SourceStringsFileType],
            SuggestedStartLocation = await GetStartFolderAsync(owner, PickerKind.SourceStrings).ConfigureAwait(true)
        }).ConfigureAwait(true);

        return RememberFile(PickerKind.SourceStrings, files.Count == 0 ? null : files[0].TryGetLocalPath());
    }

    public async Task<string?> PickComparisonSourcePathAsync(CancellationToken cancellationToken = default)
    {
        var owner = _owner.Window;
        cancellationToken.ThrowIfCancellationRequested();

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Compare with source file",
            AllowMultiple = false,
            FileTypeFilter = [ComparisonSourceFileType],
            SuggestedStartLocation = await GetStartFolderAsync(owner, PickerKind.SourceStrings).ConfigureAwait(true)
        }).ConfigureAwait(true);

        return RememberFile(PickerKind.SourceStrings, files.Count == 0 ? null : files[0].TryGetLocalPath());
    }

    public async Task<string?> PickSaveCatalogPathAsync(
        string? suggestedFileName,
        CancellationToken cancellationToken = default)
    {
        var owner = _owner.Window;
        cancellationToken.ThrowIfCancellationRequested();

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save catalog",
            SuggestedFileName = suggestedFileName ?? "catalog.json",
            DefaultExtension = "json",
            FileTypeChoices = [CatalogFileType],
            SuggestedStartLocation = await GetStartFolderAsync(owner, PickerKind.Catalog).ConfigureAwait(true)
        }).ConfigureAwait(true);

        return RememberFile(PickerKind.Catalog, file?.TryGetLocalPath());
    }

    public Task<string?> PickExportDirectoryAsync(CancellationToken cancellationToken = default) =>
        PickDirectoryAsync(PickerKind.ExportDirectory, "Export locale files", cancellationToken);

    public Task<string?> PickPreviewDirectoryAsync(CancellationToken cancellationToken = default) =>
        PickDirectoryAsync(PickerKind.PreviewDirectory, "Draft preview folder", cancellationToken);

    public Task<string?> PickProjectDirectoryAsync(CancellationToken cancellationToken = default) =>
        PickDirectoryAsync(PickerKind.ProjectDirectory, "Choose project folder", cancellationToken);

    private async Task<string?> PickDirectoryAsync(
        PickerKind kind,
        string title,
        CancellationToken cancellationToken)
    {
        var owner = _owner.Window;
        cancellationToken.ThrowIfCancellationRequested();

        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await GetStartFolderAsync(owner, kind).ConfigureAwait(true)
        }).ConfigureAwait(true);

        var folder = folders.Count == 0 ? null : folders[0].TryGetLocalPath();
        _locations.Remember(kind, folder);
        return folder;
    }

    private string? RememberFile(PickerKind kind, string? path)
    {
        if (path is not null)
        {
            _locations.Remember(kind, Path.GetDirectoryName(path));
        }

        return path;
    }

    private async Task<IStorageFolder?> GetStartFolderAsync(Window owner, PickerKind kind)
    {
        var path = _locations.Get(kind) ?? WorkspaceStorage.EnsureDirectory();
        return await owner.StorageProvider.TryGetFolderFromPathAsync(path).ConfigureAwait(true);
    }

    private static FilePickerFileType CatalogFileType { get; } = new("Localizer catalog")
    {
        Patterns = ["*.json"]
    };

    private static FilePickerFileType ComparisonSourceFileType { get; } = new("Source strings JSON or CSV")
    {
        Patterns = ["*.json", "*.csv"]
    };

    private static FilePickerFileType SourceStringsFileType { get; } = new("Source strings")
    {
        Patterns = ["*.json"]
    };
}
