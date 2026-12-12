using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.UseCases;

public sealed record ApproveTranslationRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }
}

public sealed class ApproveTranslationUseCase
{
    public UseCaseResult Execute(Catalog catalog, ApproveTranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
            catalog.Approve(EntryKey.Create(request.Key), Locale.Create(request.Locale)));
    }
}
