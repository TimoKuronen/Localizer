using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.UseCases;

public sealed record ClearTranslationRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }
}

/// <summary>
/// Removes a translation so the locale is Missing again. An absent translation stays absent.
/// </summary>
public sealed class ClearTranslationUseCase
{
    public UseCaseResult Execute(Catalog catalog, ClearTranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
            catalog.ClearTranslation(EntryKey.Create(request.Key), Locale.Create(request.Locale)));
    }
}
