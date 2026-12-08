using Localizer.Application.Drafting;
using Localizer.Application.Persistence;

namespace Localizer.Desktop.Tests.Fakes;

internal sealed class InMemoryDraftModelPreference : IDraftModelPreference
{
    public string? ModelName { get; set; }

    public string? ReadFailureMessage { get; set; }

    public string? WriteFailureMessage { get; set; }

    public Task<string?> GetAsync(CancellationToken cancellationToken = default) =>
        ReadFailureMessage is null
            ? Task.FromResult(ModelName)
            : Task.FromException<string?>(new SettingsStoreException(ReadFailureMessage));

    public Task SaveAsync(string? modelName, CancellationToken cancellationToken = default)
    {
        if (WriteFailureMessage is not null)
        {
            return Task.FromException(new SettingsStoreException(WriteFailureMessage));
        }

        ModelName = modelName;
        return Task.CompletedTask;
    }
}
