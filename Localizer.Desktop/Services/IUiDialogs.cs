using Avalonia.Controls;
using Localizer.Application.Project;
using Localizer.Application.UseCases;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Services;

public interface IUiDialogs
{
    void Attach(Window owner);

    Task<string?> PickOpenCatalogPathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickSourceStringsPathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickComparisonSourcePathAsync(CancellationToken cancellationToken = default);

    Task<string?> PickSaveCatalogPathAsync(
        string? suggestedFileName,
        CancellationToken cancellationToken = default);

    Task<string?> PickExportDirectoryAsync(CancellationToken cancellationToken = default);

    Task<string?> PickPreviewDirectoryAsync(CancellationToken cancellationToken = default);

    Task<ProjectFolderBinding?> PromptProjectFolderAsync(
        string folderPath,
        ProjectFolderBinding? existing = null);

    Task<CreateCatalogRequest?> PromptCreateCatalogAsync();

    Task<AddCatalogEntryRequest?> PromptAddEntryAsync();

    Task<UnsavedChangesChoice> PromptUnsavedChangesAsync(string message);

    Task<ConfigureCatalogSettingsRequest?> PromptCatalogSettingsAsync(ConfigureCatalogSettingsRequest current);

    Task<DraftModelChoice?> PromptDraftModelAsync(IReadOnlyList<string> models, string? savedModel);

    /// <summary>
    /// Returns the ticked item ids, or null when the user cancels.
    /// </summary>
    Task<IReadOnlyList<string>?> PromptChecklistAsync(ChecklistViewModel checklist);

    /// <summary>
    /// Completes when the search closes; the view model then holds the chosen action.
    /// </summary>
    Task ShowFindInSourceAsync(FindInSourceViewModel search);

    /// <summary>
    /// Asks a yes or no question; closing the prompt answers no.
    /// </summary>
    Task<bool> ConfirmAsync(string title, string message);

    Task ShowMessageAsync(string title, string message);

    Task ShowReportAsync(string title, string report);

    Task ShowShortcutsAsync(IReadOnlyList<ShortcutInfo> shortcuts);

    Task ShowWorkflowGuideAsync(IReadOnlyList<WorkflowSection> sections);
}
