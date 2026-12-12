using Localizer.Core.Catalogs;
using Localizer.Core.Errors;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;

namespace Localizer.Application.UseCases;

public sealed record SetTranslationDraftRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }

    public required string Text { get; init; }

    public TranslationOrigin Origin { get; init; } = TranslationOrigin.Human;

    public string? ProviderName { get; init; }

    public string? ModelName { get; init; }

    public DateTimeOffset? GeneratedAtUtc { get; init; }
}

public sealed class SetTranslationDraftUseCase
{
    public UseCaseResult Execute(Catalog catalog, SetTranslationDraftRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
        {
            var key = EntryKey.Create(request.Key);
            var locale = Locale.Create(request.Locale);

            if (request.Origin == TranslationOrigin.Model
                && (string.IsNullOrWhiteSpace(request.ProviderName) || string.IsNullOrWhiteSpace(request.ModelName)))
            {
                throw new DomainValidationException(
                    UseCaseErrorCodes.InvalidArgument,
                    "Model drafts require provider and model names.");
            }

            catalog.SetDraft(key, locale, request.Text, new TranslationProvenance
            {
                Origin = request.Origin,
                ProviderName = request.Origin == TranslationOrigin.Model ? request.ProviderName : null,
                ModelName = request.Origin == TranslationOrigin.Model ? request.ModelName : null,
                GeneratedAtUtc = request.GeneratedAtUtc
            });
        });
    }
}
