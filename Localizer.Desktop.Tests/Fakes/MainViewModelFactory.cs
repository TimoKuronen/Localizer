using Localizer.Application.Drafting;
using Localizer.Application.Persistence;
using Localizer.Application.Project;
using Localizer.Desktop.Composition;
using Localizer.Desktop.Services;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Tests.Fakes;

/// <summary>
/// The application wiring over fake host services.
/// </summary>
internal static class MainViewModelFactory
{
    public static MainViewModel Create(
        RecordingDialogs dialogs,
        ICatalogStore store,
        IProjectFolderSettingsStore projectFolderSettings,
        ITranslationDraftProvider draftProvider,
        DraftModelSettings? draftModels = null) =>
        AppComposition.CreateMainViewModel(new HostServices(
            dialogs,
            dialogs,
            dialogs,
            store,
            projectFolderSettings,
            draftProvider,
            draftModels ?? new DraftModelSettings(new FakeDraftModelCatalog([]), new InMemoryDraftModelPreference(), null),
            new FixedClock()));
}
