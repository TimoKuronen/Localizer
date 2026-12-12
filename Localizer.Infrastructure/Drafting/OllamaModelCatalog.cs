using System.Text.Json;
using Localizer.Application.Drafting;

namespace Localizer.Infrastructure.Drafting;

/// <summary>
/// Lists the chat-capable models an Ollama server has installed and picks the one to draft with.
/// </summary>
public sealed class OllamaModelCatalog : IDraftModelCatalog
{
    private readonly OllamaClient _client;
    private readonly OllamaDraftProviderOptions _options;
    private readonly IDraftModelPreference? _preference;

    /// <param name="preference">
    /// Persisted model choice used when the options do not fix a model.
    /// </param>
    public OllamaModelCatalog(
        OllamaClient client,
        OllamaDraftProviderOptions options,
        IDraftModelPreference? preference = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _preference = preference;
    }

    public async Task<IReadOnlyList<string>> ListChatModelsAsync(CancellationToken cancellationToken = default)
    {
        using var document = await _client.GetModelListAsync(cancellationToken).ConfigureAwait(false);

        if (!document.RootElement.TryGetProperty("models", out var modelsElement)
            || modelsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var names = new List<string>();
        foreach (var model in modelsElement.EnumerateArray())
        {
            if (SupportsChat(model)
                && model.TryGetProperty("name", out var nameElement)
                && nameElement.ValueKind == JsonValueKind.String
                && nameElement.GetString() is { Length: > 0 } name)
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>
    /// The installed model to draft with: the configured model, else the saved choice, else the sole chat model.
    /// </summary>
    public async Task<string> ChooseModelAsync(CancellationToken cancellationToken = default)
    {
        var chatModels = await ListChatModelsAsync(cancellationToken).ConfigureAwait(false);
        var configuredModel = _options.ModelName;
        if (string.IsNullOrWhiteSpace(configuredModel) && _preference is not null)
        {
            configuredModel = await _preference.GetAsync(cancellationToken).ConfigureAwait(false);
        }

        return ResolveModelName(configuredModel, chatModels);
    }

    // Ollama versions that omit capabilities keep every model eligible.
    private static bool SupportsChat(JsonElement model)
    {
        if (!model.TryGetProperty("capabilities", out var capabilities)
            || capabilities.ValueKind != JsonValueKind.Array)
        {
            return true;
        }

        return capabilities.EnumerateArray().Any(static capability =>
            capability.ValueKind == JsonValueKind.String && capability.GetString() == "completion");
    }

    internal static string ResolveModelName(string? configuredModel, IReadOnlyList<string> chatModels)
    {
        ArgumentNullException.ThrowIfNull(chatModels);

        if (chatModels.Count == 0)
        {
            throw new InvalidOperationException(
                "No chat-capable Ollama models are installed. Pull one with 'ollama pull <model>'.");
        }

        var available = string.Join(", ", chatModels);

        if (string.IsNullOrWhiteSpace(configuredModel))
        {
            return chatModels.Count == 1
                ? chatModels[0]
                : throw new InvalidOperationException(
                    $"Several chat-capable Ollama models are installed: {available}. Choose one in the app or set LOCALIZER_OLLAMA_MODEL.");
        }

        var matches = chatModels.Where(model => ModelMatches(model, configuredModel)).ToList();
        var exact = matches.FirstOrDefault(model =>
            string.Equals(model, configuredModel, StringComparison.OrdinalIgnoreCase)
            || string.Equals(model, configuredModel + ":latest", StringComparison.OrdinalIgnoreCase));

        if (exact is not null)
        {
            return exact;
        }

        return matches.Count == 1
            ? matches[0]
            : throw new InvalidOperationException(
                $"Ollama model '{configuredModel}' does not match a single chat-capable model. Available: {available}. Choose one in the app or set LOCALIZER_OLLAMA_MODEL.");
    }

    internal static bool ModelMatches(string installedModel, string requestedModel)
    {
        if (string.Equals(installedModel, requestedModel, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (requestedModel.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        var installedBase = installedModel.Split(':', 2)[0];
        return string.Equals(installedBase, requestedModel, StringComparison.OrdinalIgnoreCase);
    }
}
