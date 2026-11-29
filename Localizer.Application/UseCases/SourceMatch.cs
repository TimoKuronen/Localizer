using Localizer.Core.Lifecycle;

namespace Localizer.Application.UseCases;

/// <summary>
/// One required locale of an entry whose source text contains a search term.
/// </summary>
public sealed record SourceMatch
{
    public required string Key { get; init; }

    public required string SourceText { get; init; }

    public required string Locale { get; init; }

    public required TranslationEffectiveStatus Status { get; init; }

    public string? Translation { get; init; }
}
