using Localizer.Application.Drafting;

namespace Localizer.Infrastructure.Drafting;

public sealed class OllamaTranslationDraftProvider : ITranslationDraftProvider
{
    public const string ProviderName = "ollama";

    private readonly OllamaClient _client;
    private readonly OllamaModelCatalog _models;

    public OllamaTranslationDraftProvider(OllamaClient client, OllamaModelCatalog models)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _models = models ?? throw new ArgumentNullException(nameof(models));
    }

    public async Task<TranslationDraftBatchResult> DraftAsync(
        TranslationDraftBatchRequest request,
        IProgress<TranslationDraftProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var modelName = await _models.ChooseModelAsync(cancellationToken).ConfigureAwait(false);

        var systemPrompt = OllamaDraftPromptBuilder.BuildSystemPrompt(request.ProjectContext, request.Glossary);
        var results = new List<TranslationDraftItemResult>(request.Items.Count);
        var failures = new List<string>();
        var total = request.Items.Count;
        var completed = 0;
        progress?.Report(new TranslationDraftProgress(completed, total));

        foreach (var item in request.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var drafted = await DraftOneAsync(item, modelName, systemPrompt, cancellationToken)
                    .ConfigureAwait(false);
                results.Add(drafted);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException ex)
            {
                failures.Add($"{item.Key} ({item.TargetLocale}): {ex.Message}");
            }
            catch (Exception ex)
            {
                failures.Add($"{item.Key} ({item.TargetLocale}): {ex.Message}");
            }

            completed++;
            progress?.Report(new TranslationDraftProgress(completed, total));
        }

        if (results.Count == 0 && request.Items.Count > 0)
        {
            throw new InvalidOperationException(
                "All draft requests failed. " + string.Join(" ", failures));
        }

        return new TranslationDraftBatchResult
        {
            ProviderName = ProviderName,
            ModelName = modelName,
            Items = results,
            ItemFailures = failures
        };
    }

    private async Task<TranslationDraftItemResult> DraftOneAsync(
        TranslationDraftItemRequest item,
        string modelName,
        string systemPrompt,
        CancellationToken cancellationToken)
    {
        var content = await _client
            .ChatAsync(modelName, systemPrompt, OllamaDraftPromptBuilder.BuildUserPrompt(item), cancellationToken)
            .ConfigureAwait(false);

        return OllamaDraftResponseParser.ParseDraftContent(item, content);
    }
}
