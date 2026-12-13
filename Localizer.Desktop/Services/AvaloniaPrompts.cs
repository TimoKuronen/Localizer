using Avalonia.Controls;
using Localizer.Application.Project;
using Localizer.Application.UseCases;
using Localizer.Desktop.ViewModels;
using Localizer.Desktop.Views;

namespace Localizer.Desktop.Services;

public sealed class AvaloniaPrompts : IPrompts
{
    private readonly DialogOwner _owner;

    public AvaloniaPrompts(DialogOwner owner) =>
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    public async Task<ProjectFolderBinding?> PromptProjectFolderAsync(
        string folderPath,
        ProjectFolderBinding? existing = null)
    {
        var viewModel = new ProjectFolderViewModel(
            folderPath,
            ListCsvFileNames(folderPath),
            existing?.ImportFileName,
            existing?.ExportFileName);

        return await AcceptedAsync(new ProjectFolderWindow(), viewModel).ConfigureAwait(true)
            ? viewModel.ToBinding(existing?.CatalogId)
            : null;
    }

    // Top-level only: the bound folder is the one holding the exchanged CSV, not a project root to crawl.
    private static List<string> ListCsvFileNames(string folderPath)
    {
        try
        {
            return Directory
                .EnumerateFiles(folderPath, "*.csv", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .OfType<string>()
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public async Task<CreateCatalogRequest?> PromptCreateCatalogAsync()
    {
        var viewModel = new NewCatalogViewModel();
        return await AcceptedAsync(new NewCatalogWindow(), viewModel).ConfigureAwait(true)
            ? viewModel.ToRequest()
            : null;
    }

    public async Task<AddCatalogEntryRequest?> PromptAddEntryAsync()
    {
        var viewModel = new AddEntryViewModel();
        return await AcceptedAsync(new AddEntryWindow(), viewModel).ConfigureAwait(true)
            ? viewModel.ToRequest()
            : null;
    }

    // Closing the window with the title-bar button counts as Cancel.
    public async Task<UnsavedChangesChoice> PromptUnsavedChangesAsync(string message)
    {
        var window = new UnsavedChangesWindow
        {
            DataContext = new MessageViewModel { Message = message }
        };

        return await window.ShowDialog<UnsavedChangesChoice>(_owner.Window).ConfigureAwait(true);
    }

    public async Task<ConfigureCatalogSettingsRequest?> PromptCatalogSettingsAsync(
        ConfigureCatalogSettingsRequest current)
    {
        var viewModel = new CatalogSettingsViewModel(current);
        return await AcceptedAsync(new CatalogSettingsWindow(), viewModel).ConfigureAwait(true)
            ? viewModel.ToRequest()
            : null;
    }

    public async Task<DraftModelChoice?> PromptDraftModelAsync(IReadOnlyList<string> models, string? savedModel)
    {
        var viewModel = new DraftModelViewModel(models, savedModel);
        return await AcceptedAsync(new DraftModelWindow(), viewModel).ConfigureAwait(true)
            ? new DraftModelChoice(viewModel.SelectedModelName)
            : null;
    }

    public async Task<IReadOnlyList<string>?> PromptChecklistAsync(ChecklistViewModel checklist) =>
        await AcceptedAsync(new ChecklistWindow(), checklist).ConfigureAwait(true)
            ? checklist.SelectedIds
            : null;

    public async Task ShowFindInSourceAsync(FindInSourceViewModel search)
    {
        var window = new FindInSourceWindow
        {
            DataContext = search
        };

        await window.ShowDialog(_owner.Window).ConfigureAwait(true);
    }

    // Closing the window with the title-bar button counts as No.
    public Task<bool> ConfirmAsync(string title, string message) =>
        AcceptedAsync(new ConfirmWindow { Title = title }, new MessageViewModel { Message = message });

    private Task<bool> AcceptedAsync(Window window, ViewModelBase viewModel)
    {
        window.DataContext = viewModel;
        return window.ShowDialog<bool>(_owner.Window);
    }
}
