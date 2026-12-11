using Localizer.Application.Drafting;
using Localizer.Application.Time;
using Localizer.Core.Catalogs;
using Localizer.Core.Fingerprints;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.UseCases;

public sealed record RequestTranslationDraftsRequest
{
    public WorkQueueFilter Filter { get; init; } = WorkQueueFilter.Missing | WorkQueueFilter.Stale;
}

public sealed record RequestTranslationDraftsOutcome
{
    public required int RequestedCount { get; init; }

    public required int AppliedCount { get; init; }

    /// <summary>
    /// Applied drafts copied from an identical Approved translation instead of generated.
    /// </summary>
    public int ReusedCount { get; init; }

    public required IReadOnlyList<string> RejectionMessages { get; init; }
}

/// <summary>
/// What the provider returned for a drafting run, held until <see cref="RequestTranslationDraftsUseCase.Apply"/>
/// writes it into the catalog.
/// </summary>
public sealed class ReceivedDrafts
{
    internal ReceivedDrafts(
        IReadOnlyList<(string Key, string Locale, Translation Source)> reuses,
        IReadOnlyDictionary<(string Key, string Locale), List<string>> sharedKeys,
        int requestedCount,
        TranslationDraftBatchResult? batch)
    {
        Reuses = reuses;
        SharedKeys = sharedKeys;
        RequestedCount = requestedCount;
        Batch = batch;
    }

    internal IReadOnlyList<(string Key, string Locale, Translation Source)> Reuses { get; }

    internal IReadOnlyDictionary<(string Key, string Locale), List<string>> SharedKeys { get; }

    internal int RequestedCount { get; }

    internal TranslationDraftBatchResult? Batch { get; }
}

/// <summary>
/// Drafts the queued translations. Entries with identical translation inputs share one provider
/// request per locale. When Approved translations are not themselves queued, an identical Approved
/// translation is copied as a Draft, unless it equals the text the target already holds.
/// </summary>
public sealed class RequestTranslationDraftsUseCase
{
    // The queue of one run, sorted by how each item gets its text.
    private sealed class DraftPlan
    {
        public List<TranslationDraftItemRequest> Items { get; } = [];

        public List<(string Key, string Locale, Translation Source)> Reuses { get; } = [];

        // Keys sharing each requested item, the requested key first.
        public Dictionary<(string Key, string Locale), List<string>> SharedKeys { get; } = [];

        public int RequestedCount { get; set; }
    }

    private readonly ITranslationDraftProvider _draftProvider;
    private readonly IClock _clock;
    private readonly GetWorkQueueUseCase _getWorkQueue;
    private readonly SetTranslationDraftUseCase _setTranslationDraft;

    public RequestTranslationDraftsUseCase(
        ITranslationDraftProvider draftProvider,
        IClock clock,
        GetWorkQueueUseCase getWorkQueue,
        SetTranslationDraftUseCase setTranslationDraft)
    {
        _draftProvider = draftProvider ?? throw new ArgumentNullException(nameof(draftProvider));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _getWorkQueue = getWorkQueue ?? throw new ArgumentNullException(nameof(getWorkQueue));
        _setTranslationDraft = setTranslationDraft ?? throw new ArgumentNullException(nameof(setTranslationDraft));
    }

    /// <summary>
    /// Requests and applies in one call. The apply step runs on whatever context the provider call
    /// resumes on, so a host with a catalog that other threads read calls <see cref="RequestAsync"/>
    /// and <see cref="Apply"/> itself, with the apply step on the thread that owns the catalog.
    /// </summary>
    public async Task<UseCaseResult<RequestTranslationDraftsOutcome>> ExecuteAsync(
        Catalog catalog,
        RequestTranslationDraftsRequest request,
        IProgress<TranslationDraftProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var received = await RequestAsync(catalog, request, progress, cancellationToken).ConfigureAwait(false);
        return received.Succeeded && received.Value is not null
            ? Apply(catalog, received.Value)
            : UseCaseResult<RequestTranslationDraftsOutcome>.Failure(
                received.ErrorCode ?? UseCaseErrorCodes.InvalidArgument,
                received.ErrorMessage ?? "Drafting failed.");
    }

    /// <summary>
    /// Reads the queue and calls the provider. The catalog is only read, before the first await.
    /// </summary>
    public async Task<UseCaseResult<ReceivedDrafts>> RequestAsync(
        Catalog catalog,
        RequestTranslationDraftsRequest request,
        IProgress<TranslationDraftProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        var filter = request.Filter;
        if (filter == WorkQueueFilter.None)
        {
            return UseCaseResult<ReceivedDrafts>.Failure(
                UseCaseErrorCodes.InvalidArgument,
                "Drafting filter must include at least one status.");
        }

        var queue = _getWorkQueue.Execute(catalog, filter);
        if (queue.Count == 0)
        {
            return UseCaseResult<ReceivedDrafts>.Success(new ReceivedDrafts([], new Dictionary<(string Key, string Locale), List<string>>(), 0, null));
        }

        var plan = Plan(catalog, queue, filter);
        var batch = await CallProviderAsync(catalog, plan.Items, progress, cancellationToken).ConfigureAwait(false);

        return batch.Succeeded
            ? UseCaseResult<ReceivedDrafts>.Success(
                new ReceivedDrafts(plan.Reuses, plan.SharedKeys, plan.RequestedCount, batch.Value))
            : UseCaseResult<ReceivedDrafts>.Failure(batch.ErrorCode!, batch.ErrorMessage!);
    }

    // Sorts the queue into provider requests, copies of approved matches, and keys that share a request.
    private static DraftPlan Plan(Catalog catalog, IReadOnlyList<WorkQueueItem> queue, WorkQueueFilter filter)
    {
        var approved = filter.HasFlag(WorkQueueFilter.Approved)
            ? new Dictionary<(Fingerprint, Locale), Translation>()
            : FindApprovedTranslations(catalog);
        var plan = new DraftPlan();
        var requestedGroups = new Dictionary<(Fingerprint, Locale), string>();

        foreach (var item in queue)
        {
            if (!catalog.Entries.TryGetValue(item.Key, out var entry))
            {
                continue;
            }

            plan.RequestedCount++;
            var group = (catalog.GetCurrentFingerprint(entry), item.Locale);

            // Equal text means the copy would repeat what is being drafted again.
            if (approved.TryGetValue(group, out var match)
                && !string.Equals(
                    entry.Translations.GetValueOrDefault(item.Locale)?.Text,
                    match.Text,
                    StringComparison.Ordinal))
            {
                plan.Reuses.Add((entry.Key.Value, item.Locale.Value, match));
                continue;
            }

            if (requestedGroups.TryGetValue(group, out var requestedKey))
            {
                plan.SharedKeys[(requestedKey, item.Locale.Value)].Add(entry.Key.Value);
                continue;
            }

            requestedGroups.Add(group, entry.Key.Value);
            plan.SharedKeys.Add((entry.Key.Value, item.Locale.Value), [entry.Key.Value]);
            plan.Items.Add(ToItemRequest(catalog, entry, item.Locale));
        }

        return plan;
    }

    private static TranslationDraftItemRequest ToItemRequest(Catalog catalog, CatalogEntry entry, Locale locale) =>
        new()
        {
            Key = entry.Key.Value,
            TargetLocale = locale.Value,
            SourceLocale = catalog.SourceLocale.Value,
            SourceText = entry.SourceText,
            DeveloperNotes = entry.DeveloperNotes,
            Context = entry.Context.Values,
            Constraints = entry.Constraints,
            SyntaxProfile = MessageSyntaxProfileNames.ToName(catalog.GetEffectiveSyntaxProfile(entry))
        };

    // A successful result without a batch means there was nothing to request.
    private async Task<UseCaseResult<TranslationDraftBatchResult?>> CallProviderAsync(
        Catalog catalog,
        List<TranslationDraftItemRequest> items,
        IProgress<TranslationDraftProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return UseCaseResult<TranslationDraftBatchResult?>.Success(null);
        }

        TranslationDraftBatchResult batch;
        try
        {
            batch = await _draftProvider
                .DraftAsync(
                    new TranslationDraftBatchRequest
                    {
                        Items = items,
                        ProjectContext = catalog.ProjectContext,
                        Glossary = catalog.Glossary
                    },
                    progress,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UseCaseResult<TranslationDraftBatchResult?>.Failure(
                UseCaseErrorCodes.DraftProviderFailed,
                $"Draft provider failed: {ex.Message}");
        }

        return string.IsNullOrWhiteSpace(batch.ProviderName) || string.IsNullOrWhiteSpace(batch.ModelName)
            ? UseCaseResult<TranslationDraftBatchResult?>.Failure(
                UseCaseErrorCodes.DraftProviderInvalidResponse,
                "Draft provider must report provider and model names.")
            : UseCaseResult<TranslationDraftBatchResult?>.Success(batch);
    }

    /// <summary>
    /// Writes the received drafts into the catalog as Drafts. Runs synchronously, so the caller chooses the thread.
    /// </summary>
    public UseCaseResult<RequestTranslationDraftsOutcome> Apply(Catalog catalog, ReceivedDrafts received)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(received);

        var rejections = new List<string>(received.Batch?.ItemFailures ?? []);

        // Applied only after the provider succeeds, so a failed run leaves the catalog unchanged.
        var reused = ApplyReuses(catalog, received.Reuses, rejections);
        var applied = reused + ApplyBatch(catalog, received, rejections);

        return UseCaseResult<RequestTranslationDraftsOutcome>.Success(new RequestTranslationDraftsOutcome
        {
            RequestedCount = received.RequestedCount,
            AppliedCount = applied,
            ReusedCount = reused,
            RejectionMessages = rejections
        });
    }

    private int ApplyReuses(
        Catalog catalog,
        IReadOnlyList<(string Key, string Locale, Translation Source)> reuses,
        List<string> rejections)
    {
        var applied = 0;
        foreach (var (key, locale, source) in reuses)
        {
            if (Store(catalog, new SetTranslationDraftRequest
            {
                Key = key,
                Locale = locale,
                Text = source.Text,
                Origin = source.Provenance.Origin,
                ProviderName = source.Provenance.ProviderName,
                ModelName = source.Provenance.ModelName,
                GeneratedAtUtc = source.Provenance.GeneratedAtUtc
            }, rejections))
            {
                applied++;
            }
        }

        return applied;
    }

    // Stores each correlated result under every key that shared its request; anything else is rejected.
    private int ApplyBatch(Catalog catalog, ReceivedDrafts received, List<string> rejections)
    {
        if (received.Batch is not { } batch)
        {
            return 0;
        }

        var seen = new HashSet<(string Key, string Locale)>();
        var applied = 0;
        var generatedAt = _clock.UtcNow;

        foreach (var result in batch.Items)
        {
            if (string.IsNullOrWhiteSpace(result.Key) || string.IsNullOrWhiteSpace(result.TargetLocale))
            {
                rejections.Add("Rejected draft with missing key or locale.");
                continue;
            }

            var pair = (result.Key, result.TargetLocale);
            if (!received.SharedKeys.TryGetValue(pair, out var keys))
            {
                rejections.Add($"Rejected unexpected draft for '{result.Key}' ({result.TargetLocale}).");
                continue;
            }

            if (!seen.Add(pair))
            {
                rejections.Add($"Rejected duplicate draft for '{result.Key}' ({result.TargetLocale}).");
                continue;
            }

            if (result.Text is null)
            {
                rejections.Add($"Rejected empty text payload for '{result.Key}' ({result.TargetLocale}).");
                continue;
            }

            foreach (var key in keys)
            {
                if (Store(catalog, new SetTranslationDraftRequest
                {
                    Key = key,
                    Locale = result.TargetLocale,
                    Text = result.Text,
                    Origin = TranslationOrigin.Model,
                    ProviderName = batch.ProviderName,
                    ModelName = batch.ModelName,
                    GeneratedAtUtc = generatedAt
                }, rejections))
                {
                    applied++;
                }
            }
        }

        return applied;
    }

    // The first Approved translation in key order stands for each set of identical inputs.
    private static Dictionary<(Fingerprint, Locale), Translation> FindApprovedTranslations(Catalog catalog)
    {
        var approved = new Dictionary<(Fingerprint, Locale), Translation>();
        foreach (var entry in catalog.Entries.Values.OrderBy(entry => entry.Key.Value, StringComparer.Ordinal))
        {
            var fingerprint = catalog.GetCurrentFingerprint(entry);
            foreach (var (locale, translation) in entry.Translations)
            {
                if (catalog.GetEffectiveStatus(entry, locale) == TranslationEffectiveStatus.Approved)
                {
                    approved.TryAdd((fingerprint, locale), translation);
                }
            }
        }

        return approved;
    }

    private bool Store(Catalog catalog, SetTranslationDraftRequest request, List<string> rejections)
    {
        var result = _setTranslationDraft.Execute(catalog, request);
        if (!result.Succeeded)
        {
            rejections.Add(
                $"Failed to store draft for '{request.Key}' ({request.Locale}): {result.ErrorMessage}");
        }

        return result.Succeeded;
    }
}
