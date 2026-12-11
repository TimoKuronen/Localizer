using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.UseCases;

public sealed record InvalidateTranslationRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }
}

public sealed class InvalidateTranslationUseCase
{
    public UseCaseResult Execute(Catalog catalog, InvalidateTranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
            catalog.Invalidate(EntryKey.Create(request.Key), Locale.Create(request.Locale)));
    }
}
