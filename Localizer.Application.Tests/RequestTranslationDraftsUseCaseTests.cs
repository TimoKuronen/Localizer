using Localizer.Application.Drafting;
using Localizer.Application.Time;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class RequestTranslationDraftsUseCaseTests
{
    [Test]
    public async Task RequestDrafts_AsksOnceForIdenticalEntries()
    {
        var catalog = CreateCatalog();
        AddEntry(catalog, "a", "Start");
        AddEntry(catalog, "b", "Start");
        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "a", TargetLocale = "es", Text = "Empezar" });

        var result = await CreateUseCase(provider, new FixedClock(default))
            .ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(provider.LastRequest!.Items.Select(item => item.Key), Is.EqualTo(new[] { "a" }));
        Assert.That(result.Value!.RequestedCount, Is.EqualTo(2));
        Assert.That(result.Value.AppliedCount, Is.EqualTo(2));
        Assert.That(StoredText(catalog, "b"), Is.EqualTo("Empezar"));
    }

    [Test]
    public async Task RequestDrafts_CopiesAnIdenticalApprovedTranslationAsDraft()
    {
        var catalog = CreateCatalog();
        AddEntry(catalog, "a", "Start");
        AddEntry(catalog, "b", "Start");
        ApproveText(catalog, "a", "Empezar");
        var provider = new FakeDraftProvider();

        var result = await CreateUseCase(provider, new FixedClock(default))
            .ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(provider.LastRequest, Is.Null);
        Assert.That(result.Value!.ReusedCount, Is.EqualTo(1));
        Assert.That(StoredText(catalog, "b"), Is.EqualTo("Empezar"));
        Assert.That(
            catalog.GetEffectiveStatus(catalog.Entries[EntryKey.Create("b")], Locale.Create("es")),
            Is.EqualTo(TranslationEffectiveStatus.Draft));
    }

    [Test]
    public async Task RequestDrafts_GeneratesAgainWhenTheTargetAlreadyHoldsTheApprovedText()
    {
        var catalog = CreateCatalog();
        AddEntry(catalog, "a", "Start");
        AddEntry(catalog, "b", "Start");
        ApproveText(catalog, "a", "Empezar");
        ApproveText(catalog, "b", "Empezar");
        Assert.That(
            new InvalidateTranslationUseCase()
                .Execute(catalog, new InvalidateTranslationRequest { Key = "b", Locale = "es" })
                .Succeeded,
            Is.True);
        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "b", TargetLocale = "es", Text = "Iniciar" });

        await CreateUseCase(provider, new FixedClock(default))
            .ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(StoredText(catalog, "b"), Is.EqualTo("Iniciar"));
    }

    private static void AddEntry(Catalog catalog, string key, string source)
    {
        var added = new AddCatalogEntryUseCase().Execute(
            catalog,
            new AddCatalogEntryRequest { Key = key, SourceText = source });
        Assert.That(added.Succeeded, Is.True, added.ErrorMessage);
    }

    private static void ApproveText(Catalog catalog, string key, string text)
    {
        var drafted = new SetTranslationDraftUseCase().Execute(
            catalog,
            new SetTranslationDraftRequest { Key = key, Locale = "es", Text = text });
        Assert.That(drafted.Succeeded, Is.True, drafted.ErrorMessage);
        var approved = new ApproveTranslationUseCase().Execute(
            catalog,
            new ApproveTranslationRequest { Key = key, Locale = "es" });
        Assert.That(approved.Succeeded, Is.True, approved.ErrorMessage);
    }

    private static string StoredText(Catalog catalog, string key) =>
        catalog.Entries[EntryKey.Create(key)].Translations[Locale.Create("es")].Text;

    [Test]
    public async Task RequestDrafts_AppliesModelDraftsWithProvenance()
    {
        var catalog = CreateCatalog();
        catalog.SetDraftGuidance("A calm habit app.", "es: habit = habito");
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start",
            DeveloperNotes = "Short verb for the main menu button."
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.quit",
            SourceText = "Quit"
        });

        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "ui.start", TargetLocale = "es", Text = "Empezar" },
            new TranslationDraftItemResult { Key = "ui.quit", TargetLocale = "es", Text = "Salir" });
        var clock = new FixedClock(new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));
        var useCase = CreateUseCase(provider, clock);

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.RequestedCount, Is.EqualTo(2));
        Assert.That(result.Value.AppliedCount, Is.EqualTo(2));
        Assert.That(result.Value.RejectionMessages, Is.Empty);

        var start = catalog.Entries[EntryKey.Create("ui.start")].Translations[Locale.Create("es")];
        Assert.That(start.State, Is.EqualTo(TranslationState.Draft));
        Assert.That(start.Text, Is.EqualTo("Empezar"));
        Assert.That(start.Provenance.Origin, Is.EqualTo(TranslationOrigin.Model));
        Assert.That(start.Provenance.ProviderName, Is.EqualTo("fake"));
        Assert.That(start.Provenance.ModelName, Is.EqualTo("test-model"));
        Assert.That(start.Provenance.GeneratedAtUtc, Is.EqualTo(clock.UtcNow));
        Assert.That(catalog.GetEffectiveStatus(catalog.Entries[EntryKey.Create("ui.start")], Locale.Create("es")),
            Is.EqualTo(TranslationEffectiveStatus.Draft));

        Assert.That(provider.LastRequest, Is.Not.Null);
        Assert.That(provider.LastRequest!.Items, Has.Count.EqualTo(2));
        Assert.That(provider.LastRequest.ProjectContext, Is.EqualTo("A calm habit app."));
        Assert.That(provider.LastRequest.Glossary, Is.EqualTo("es: habit = habito"));
        var startRequest = provider.LastRequest.Items.Single(item => item.Key == "ui.start");
        Assert.That(startRequest.DeveloperNotes, Is.EqualTo("Short verb for the main menu button."));
        Assert.That(startRequest.SourceText, Is.EqualTo("Start"));
        Assert.That(startRequest.TargetLocale, Is.EqualTo("es"));
        Assert.That(startRequest.SyntaxProfile, Is.EqualTo("plain"));
    }

    [Test]
    public async Task RequestDrafts_DoesNotAutoApprove()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var useCase = CreateUseCase(
            new FakeDraftProvider(
                new TranslationDraftItemResult { Key = "ui.start", TargetLocale = "es", Text = "Empezar" }),
            new FixedClock(DateTimeOffset.UnixEpoch));

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(result.Succeeded, Is.True);
        Assert.That(
            catalog.Entries[EntryKey.Create("ui.start")].Translations[Locale.Create("es")].State,
            Is.EqualTo(TranslationState.Draft));
        Assert.That(
            catalog.GetEffectiveStatus(catalog.Entries[EntryKey.Create("ui.start")], Locale.Create("es")),
            Is.Not.EqualTo(TranslationEffectiveStatus.Approved));
    }

    [Test]
    public async Task RequestDrafts_RejectsUnexpectedAndDuplicateResults()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var useCase = CreateUseCase(
            new FakeDraftProvider(
                new TranslationDraftItemResult { Key = "ui.start", TargetLocale = "es", Text = "Empezar" },
                new TranslationDraftItemResult { Key = "ui.start", TargetLocale = "es", Text = "Iniciar" },
                new TranslationDraftItemResult { Key = "ui.other", TargetLocale = "es", Text = "Otro" }),
            new FixedClock(DateTimeOffset.UnixEpoch));

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.AppliedCount, Is.EqualTo(1));
        Assert.That(result.Value.RejectionMessages, Has.Count.EqualTo(2));
        Assert.That(
            catalog.Entries[EntryKey.Create("ui.start")].Translations[Locale.Create("es")].Text,
            Is.EqualTo("Empezar"));
    }

    [Test]
    public async Task RequestDrafts_ProviderFailureDoesNotCorruptCatalog()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var useCase = CreateUseCase(
            new ThrowingDraftProvider(),
            new FixedClock(DateTimeOffset.UnixEpoch));

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.DraftProviderFailed));
        Assert.That(catalog.Entries[EntryKey.Create("ui.start")].Translations, Is.Empty);
    }

    [Test]
    public async Task RequestDrafts_OnlyTargetsMissingAndStale()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.missing",
            SourceText = "Missing"
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.draft",
            SourceText = "Draft"
        });
        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.draft",
            Locale = "es",
            Text = "Borrador"
        });

        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "ui.missing", TargetLocale = "es", Text = "Falta" });
        var useCase = CreateUseCase(provider, new FixedClock(DateTimeOffset.UnixEpoch));

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest());

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.RequestedCount, Is.EqualTo(1));
        Assert.That(provider.LastRequest!.Items.Single().Key, Is.EqualTo("ui.missing"));
        Assert.That(
            catalog.Entries[EntryKey.Create("ui.draft")].Translations[Locale.Create("es")].Text,
            Is.EqualTo("Borrador"));
    }

    [Test]
    public async Task RequestDrafts_AllFilterIncludesApprovedAndDraft()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.approved",
            SourceText = "Approved"
        });
        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.approved",
            Locale = "es",
            Text = "Aprobado"
        });
        new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.approved",
            Locale = "es"
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.missing",
            SourceText = "Missing"
        });

        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "ui.approved", TargetLocale = "es", Text = "Nuevo" },
            new TranslationDraftItemResult { Key = "ui.missing", TargetLocale = "es", Text = "Falta" });
        var useCase = CreateUseCase(provider, new FixedClock(DateTimeOffset.UnixEpoch));

        var result = await useCase.ExecuteAsync(
            catalog,
            new RequestTranslationDraftsRequest { Filter = WorkQueueFilter.AllStatuses });

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.RequestedCount, Is.EqualTo(2));
        Assert.That(result.Value.AppliedCount, Is.EqualTo(2));
        Assert.That(
            catalog.Entries[EntryKey.Create("ui.approved")].Translations[Locale.Create("es")].State,
            Is.EqualTo(TranslationState.Draft));
        Assert.That(
            catalog.Entries[EntryKey.Create("ui.approved")].Translations[Locale.Create("es")].Text,
            Is.EqualTo("Nuevo"));
    }

    [Test]
    public async Task RequestDrafts_ForwardsProviderProgress()
    {
        var catalog = CreateCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.quit",
            SourceText = "Quit"
        });

        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "ui.start", TargetLocale = "es", Text = "Empezar" },
            new TranslationDraftItemResult { Key = "ui.quit", TargetLocale = "es", Text = "Salir" });
        var useCase = CreateUseCase(provider, new FixedClock(DateTimeOffset.UnixEpoch));
        var progress = new RecordingProgress();

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest(), progress);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(progress.Reports, Is.EqualTo(new[]
        {
            new TranslationDraftProgress(0, 2),
            new TranslationDraftProgress(1, 2),
            new TranslationDraftProgress(2, 2)
        }));
    }

    [Test]
    public async Task RequestDrafts_EmptyQueueReportsNoProgress()
    {
        var catalog = CreateCatalog();
        var provider = new FakeDraftProvider();
        var useCase = CreateUseCase(provider, new FixedClock(DateTimeOffset.UnixEpoch));
        var progress = new RecordingProgress();

        var result = await useCase.ExecuteAsync(catalog, new RequestTranslationDraftsRequest(), progress);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.RequestedCount, Is.Zero);
        Assert.That(progress.Reports, Is.Empty);
        Assert.That(provider.LastRequest, Is.Null);
    }

    [Test]
    public async Task RequestAsync_LeavesTheCatalogUnchangedUntilApply()
    {
        var catalog = CreateCatalog();
        AddEntry(catalog, "a", "Start");
        var provider = new FakeDraftProvider(
            new TranslationDraftItemResult { Key = "a", TargetLocale = "es", Text = "Empezar" });
        var useCase = CreateUseCase(provider, new FixedClock(default));

        var received = await useCase.RequestAsync(catalog, new RequestTranslationDraftsRequest());
        var untouched = catalog.Entries[EntryKey.Create("a")].Translations.Count;
        var outcome = useCase.Apply(catalog, received.Value!);

        Assert.Multiple(() =>
        {
            Assert.That(received.Succeeded, Is.True);
            Assert.That(untouched, Is.Zero);
            Assert.That(outcome.Value!.AppliedCount, Is.EqualTo(1));
            Assert.That(StoredText(catalog, "a"), Is.EqualTo("Empezar"));
        });
    }

    private static RequestTranslationDraftsUseCase CreateUseCase(
        ITranslationDraftProvider provider,
        IClock clock) =>
        new(provider, clock, new GetWorkQueueUseCase(), new SetTranslationDraftUseCase());

    private static Catalog CreateCatalog()
    {
        var result = new CreateCatalogUseCase().Execute(new CreateCatalogRequest
        {
            CatalogId = "demo",
            SourceLocale = "en",
            RequiredLocales = ["es"],
            DefaultSyntaxProfile = MessageSyntaxProfile.Plain
        });
        Assert.That(result.Succeeded, Is.True);
        return result.Value!;
    }

    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }

    private sealed class FakeDraftProvider : ITranslationDraftProvider
    {
        private readonly IReadOnlyList<TranslationDraftItemResult> _items;

        public FakeDraftProvider(params TranslationDraftItemResult[] items)
        {
            _items = items;
        }

        public TranslationDraftBatchRequest? LastRequest { get; private set; }

        public Task<TranslationDraftBatchResult> DraftAsync(
            TranslationDraftBatchRequest request,
            IProgress<TranslationDraftProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            for (var completed = 0; completed <= request.Items.Count; completed++)
            {
                progress?.Report(new TranslationDraftProgress(completed, request.Items.Count));
            }

            return Task.FromResult(new TranslationDraftBatchResult
            {
                ProviderName = "fake",
                ModelName = "test-model",
                Items = _items
            });
        }
    }

    private sealed class ThrowingDraftProvider : ITranslationDraftProvider
    {
        public Task<TranslationDraftBatchResult> DraftAsync(
            TranslationDraftBatchRequest request,
            IProgress<TranslationDraftProgress>? progress = null,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("provider offline");
    }

    // Records synchronously; Progress<T> would post to a captured context and race the assertions.
    private sealed class RecordingProgress : IProgress<TranslationDraftProgress>
    {
        public List<TranslationDraftProgress> Reports { get; } = [];

        public void Report(TranslationDraftProgress value) => Reports.Add(value);
    }
}
