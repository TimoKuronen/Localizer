using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Localizer.Infrastructure.Drafting;

/// <summary>
/// The HTTP calls to an Ollama server. Failures surface as <see cref="InvalidOperationException"/> with a
/// message that says what to do about it.
/// </summary>
public sealed class OllamaClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly OllamaDraftProviderOptions _options;

    public OllamaClient(HttpClient httpClient, OllamaDraftProviderOptions options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// The server's installed models, as the parsed reply of its model list.
    /// </summary>
    public async Task<JsonDocument> GetModelListAsync(CancellationToken cancellationToken)
    {
        using var response = await SendModelListRequestAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Ollama model list failed with {(int)response.StatusCode}: {Truncate(body, 240)}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The text of the model's reply to one system and user prompt, asking for a JSON reply.
    /// </summary>
    public async Task<string> ChatAsync(
        string modelName,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
    {
        var payload = new ChatRequest
        {
            Model = modelName,
            Stream = false,
            Format = "json",
            Think = false,
            Options = new ChatOptions
            {
                Temperature = _options.Temperature,
                NumCtx = _options.ContextTokens
            },
            Messages =
            [
                new ChatMessage { Role = "system", Content = systemPrompt },
                new ChatMessage { Role = "user", Content = userPrompt }
            ]
        };

        using var response = await _httpClient
            .PostAsJsonAsync("api/chat", payload, SerializerOptions, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Ollama returned {(int)response.StatusCode}: {Truncate(body, 240)}");
        }

        var chat = await response.Content
            .ReadFromJsonAsync<ChatResponse>(SerializerOptions, cancellationToken)
            .ConfigureAwait(false);

        var content = chat?.Message?.Content;
        return string.IsNullOrWhiteSpace(content)
            ? throw new InvalidOperationException("Ollama returned an empty message.")
            : content;
    }

    private async Task<HttpResponseMessage> SendModelListRequestAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.GetAsync("api/tags", cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                $"Could not reach Ollama at {_options.BaseAddress}. Start Ollama or set LOCALIZER_OLLAMA_URL.",
                ex);
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "...";

    private sealed class ChatRequest
    {
        [JsonPropertyName("model")]
        public required string Model { get; init; }

        [JsonPropertyName("stream")]
        public bool Stream { get; init; }

        [JsonPropertyName("format")]
        public string? Format { get; init; }

        [JsonPropertyName("think")]
        public bool Think { get; init; }

        [JsonPropertyName("options")]
        public required ChatOptions Options { get; init; }

        [JsonPropertyName("messages")]
        public required IReadOnlyList<ChatMessage> Messages { get; init; }
    }

    private sealed class ChatOptions
    {
        [JsonPropertyName("temperature")]
        public double Temperature { get; init; }

        [JsonPropertyName("num_ctx")]
        public int NumCtx { get; init; }
    }

    private sealed class ChatMessage
    {
        [JsonPropertyName("role")]
        public required string Role { get; init; }

        [JsonPropertyName("content")]
        public required string Content { get; init; }
    }

    private sealed class ChatResponse
    {
        [JsonPropertyName("message")]
        public ChatMessage? Message { get; init; }
    }
}
