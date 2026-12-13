using Localizer.Application.Export;
using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Application.Project;
using Localizer.Application.UseCases;
using Localizer.Desktop.Services;
using Localizer.Desktop.ViewModels;
using Localizer.Infrastructure.Drafting;
using Localizer.Infrastructure.Export;
using Localizer.Infrastructure.Import;
using Localizer.Infrastructure.Persistence.Json;
using Localizer.Infrastructure.Time;

namespace Localizer.Desktop.Composition;

public static class AppComposition
{
    public static (MainViewModel MainViewModel, DialogOwner DialogOwner) Create()
    {
        ICatalogStore store = new JsonCatalogStore();
        ICatalogExporter exporter = new CompactLocaleJsonExporter();
        IStringTableCsvExporter stringTableCsvExporter = new UnityCsvExporter();
        IStringTableCsvReader stringTableCsvReader = new UnityCsvReader();
        var projectFolderSettingsPath = Path.Combine(WorkspaceStorage.EnsureDirectory(), "project-folders.json");
        IProjectFolderSettingsStore projectFolderSettings = new JsonProjectFolderSettingsStore(projectFolderSettingsPath);
        var dialogOwner = new DialogOwner();
        var pickers = new AvaloniaFilePickers(
            dialogOwner,
            new PickerLocations(Path.Combine(WorkspaceStorage.EnsureDirectory(), "picker-locations.json")));

        var ollamaOptions = CreateOllamaOptions();
        var httpClient = new HttpClient
        {
            BaseAddress = ollamaOptions.BaseAddress,
            Timeout = ollamaOptions.RequestTimeout
        };
        var draftModelPath = Path.Combine(WorkspaceStorage.EnsureDirectory(), "draft-model.json");
        var draftModelPreference = new JsonDraftModelPreferenceStore(draftModelPath);
        var ollamaClient = new OllamaClient(httpClient, ollamaOptions);
        var modelCatalog = new OllamaModelCatalog(ollamaClient, ollamaOptions, draftModelPreference);
        var draftProvider = new OllamaTranslationDraftProvider(ollamaClient, modelCatalog);
        var draftModels = new DraftModelSettings(modelCatalog, draftModelPreference, ollamaOptions.ModelName);
        var clock = new SystemClock();

        var getWorkQueue = new GetWorkQueueUseCase();
        var setTranslationDraft = new SetTranslationDraftUseCase();
        var mergeStringTableCsvImport = new MergeStringTableCsvImportUseCase();

        var session = new CatalogSession(
            projectFolderSettings,
            new CreateCatalogUseCase(),
            new ConfigureCatalogSettingsUseCase(),
            new OpenCatalogUseCase(store),
            new SaveCatalogUseCase(store),
            new ExportCatalogUseCase(exporter),
            new ImportStringTableCsvUseCase(stringTableCsvReader, mergeStringTableCsvImport),
            new ExportStringTableCsvUseCase(stringTableCsvExporter),
            new ImportSourceStringsUseCase(new SourceStringsJsonReader(), new MergeSourceStringsUseCase()),
            new ExportDraftPreviewUseCase(new DraftPreviewJsonWriter()),
            new FindEntriesNotInSourceUseCase(new SourceStringsJsonReader(), stringTableCsvReader));

        var mainViewModel = new MainViewModel(
            pickers,
            new AvaloniaPrompts(dialogOwner),
            new AvaloniaMessageWindows(dialogOwner),
            session,
            draftModels,
            new AddCatalogEntryUseCase(),
            new UpdateCatalogEntryUseCase(),
            new RemoveCatalogEntryUseCase(),
            setTranslationDraft,
            new ClearTranslationUseCase(),
            new ApproveTranslationUseCase(),
            new ApproveStaleTranslationUseCase(),
            new FindMatchingTranslationsUseCase(),
            new ApproveMatchingTranslationsUseCase(),
            new FindSourceMatchesUseCase(),
            new MarkForRedraftUseCase(new InvalidateTranslationUseCase()),
            new InvalidateTranslationUseCase(),
            new RequestTranslationDraftsUseCase(draftProvider, clock, getWorkQueue, setTranslationDraft),
            new GetCatalogStatusSummaryUseCase(),
            new ValidateCatalogUseCase(),
            new FindAdjacentReviewItemUseCase(getWorkQueue));

        return (mainViewModel, dialogOwner);
    }

    private static OllamaDraftProviderOptions CreateOllamaOptions()
    {
        var baseUrl = Environment.GetEnvironmentVariable("LOCALIZER_OLLAMA_URL");
        var model = Environment.GetEnvironmentVariable("LOCALIZER_OLLAMA_MODEL");

        return new OllamaDraftProviderOptions
        {
            BaseAddress = Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
                ? uri
                : new Uri("http://127.0.0.1:11434/"),
            ModelName = string.IsNullOrWhiteSpace(model) ? null : model.Trim()
        };
    }
}
