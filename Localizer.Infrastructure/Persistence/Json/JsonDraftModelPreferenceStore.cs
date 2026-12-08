using Localizer.Application.Drafting;

namespace Localizer.Infrastructure.Persistence.Json;

public sealed class JsonDraftModelPreferenceStore : IDraftModelPreference
{
    private readonly string _settingsPath;

    public JsonDraftModelPreferenceStore(string settingsPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        _settingsPath = settingsPath;
    }

    public async Task<string?> GetAsync(CancellationToken cancellationToken = default)
    {
        var document = await JsonSettingsFile
            .ReadAsync<DraftModelDocument>(_settingsPath, cancellationToken)
            .ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(document?.ModelName) ? null : document.ModelName;
    }

    public Task SaveAsync(string? modelName, CancellationToken cancellationToken = default)
    {
        var document = new DraftModelDocument
        {
            ModelName = string.IsNullOrWhiteSpace(modelName) ? null : modelName.Trim()
        };
        return JsonSettingsFile.WriteAsync(_settingsPath, document, cancellationToken);
    }

    private sealed class DraftModelDocument
    {
        public string? ModelName { get; set; }
    }
}
