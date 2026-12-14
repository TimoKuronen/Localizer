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

        var mainViewModel = CreateMainViewModel(new HostServices(
            pickers,
            new AvaloniaPrompts(dialogOwner),
            new AvaloniaMessageWindows(dialogOwner),
            store,
            projectFolderSettings,
            draftProvider,
            draftModels,
            clock));

        return (mainViewModel, dialogOwner);
    }

    /// <summary>
    /// Wires the view models and use cases over the given host services.
    /// </summary>
    public static MainViewModel CreateMainViewModel(HostServices host)
    {
        var getWorkQueue = new GetWorkQueueUseCase();
        var setTranslationDraft = new SetTranslationDraftUseCase();
        var removeEntry = new RemoveCatalogEntryUseCase();
        var invalidateTranslation = new InvalidateTranslationUseCase();
        var stringTableCsvReader = new UnityCsvReader();

        var session = new CatalogSession(
            host.ProjectFolderSettings,
            new CreateCatalogUseCase(),
            new ConfigureCatalogSettingsUseCase(),
            new OpenCatalogUseCase(host.Store),
            new SaveCatalogUseCase(host.Store),
            new ExportCatalogUseCase(new CompactLocaleJsonExporter()),
            new ImportStringTableCsvUseCase(stringTableCsvReader, new MergeStringTableCsvImportUseCase()),
            new ExportStringTableCsvUseCase(new UnityCsvExporter()),
            new ImportSourceStringsUseCase(new SourceStringsJsonReader(), new MergeSourceStringsUseCase()),
            new ExportDraftPreviewUseCase(new DraftPreviewJsonWriter()),
            new FindEntriesNotInSourceUseCase(new SourceStringsJsonReader(), stringTableCsvReader));

        var document = new CatalogDocumentViewModel(
            session,
            new ActivityViewModel(),
            host.Messages,
            new EntryEditorViewModel(
                host.Messages,
                new UpdateCatalogEntryUseCase(),
                setTranslationDraft,
                new ClearTranslationUseCase()),
            new GetCatalogStatusSummaryUseCase(),
            new ValidateCatalogUseCase());
        var exchange = new ExchangeViewModel(document, host.Pickers, host.Prompts, host.Messages, removeEntry);
        var review = new ReviewViewModel(
            document,
            host.Prompts,
            host.Messages,
            new ApproveTranslationUseCase(),
            new ApproveStaleTranslationUseCase(),
            invalidateTranslation,
            new FindAdjacentReviewItemUseCase(getWorkQueue),
            new FindMatchingTranslationsUseCase(),
            new ApproveMatchingTranslationsUseCase());

        return new MainViewModel(
            document,
            new CatalogCommandsViewModel(
                document,
                exchange,
                host.Pickers,
                host.Prompts,
                host.Messages,
                new AddCatalogEntryUseCase(),
                removeEntry),
            new DraftingViewModel(
                document,
                host.Prompts,
                host.Messages,
                new RequestTranslationDraftsUseCase(host.DraftProvider, host.Clock, getWorkQueue, setTranslationDraft),
                host.DraftModels),
            review,
            new SearchViewModel(
                document,
                host.Prompts,
                host.Messages,
                new FindSourceMatchesUseCase(),
                new MarkForRedraftUseCase(invalidateTranslation)),
            exchange,
            host.Messages);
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
