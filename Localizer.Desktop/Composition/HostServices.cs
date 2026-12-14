using Localizer.Application.Drafting;
using Localizer.Application.Persistence;
using Localizer.Application.Project;
using Localizer.Application.Time;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.Composition;

/// <summary>
/// The parts of the application that reach outside the process: dialogs, storage, the model server and the clock.
/// </summary>
public sealed record HostServices(
    IFilePickers Pickers,
    IPrompts Prompts,
    IMessageWindows Messages,
    ICatalogStore Store,
    IProjectFolderSettingsStore ProjectFolderSettings,
    ITranslationDraftProvider DraftProvider,
    DraftModelSettings DraftModels,
    IClock Clock);
