using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.UseCases;

public sealed record ApproveStaleTranslationRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }
}

/// <summary>
/// Keeps the text of a Stale translation and approves it against the current source inputs.
/// A blocked approval leaves the translation unchanged.
/// </summary>
public sealed class ApproveStaleTranslationUseCase
{
    public UseCaseResult Execute(Catalog catalog, ApproveStaleTranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
            catalog.ApproveStale(EntryKey.Create(request.Key), Locale.Create(request.Locale)));
    }
}
