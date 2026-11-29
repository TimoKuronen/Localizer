using Localizer.Core.Catalogs;

namespace Localizer.Application.UseCases;

public sealed record MarkForRedraftRequest
{
    public required IReadOnlyList<(string Key, string Locale)> Targets { get; init; }

    /// <summary>
    /// Term guidance appended to the catalog glossary so later drafts follow it.
    /// </summary>
    public string? GlossaryLine { get; init; }
}

public sealed record MarkForRedraftOutcome
{
    public required int MarkedCount { get; init; }

    public required bool GlossaryChanged { get; init; }

    public required IReadOnlyList<string> FailureMessages { get; init; }
}

/// <summary>
/// Marks several translations Stale, keeping their text, and records an optional glossary line.
/// </summary>
public sealed class MarkForRedraftUseCase
{
    private readonly InvalidateTranslationUseCase _invalidate;

    public MarkForRedraftUseCase(InvalidateTranslationUseCase invalidate)
    {
        _invalidate = invalidate ?? throw new ArgumentNullException(nameof(invalidate));
    }

    public MarkForRedraftOutcome Execute(Catalog catalog, MarkForRedraftRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        var marked = 0;
        var failures = new List<string>();
        foreach (var (key, locale) in request.Targets)
        {
            var result = _invalidate.Execute(catalog, new InvalidateTranslationRequest { Key = key, Locale = locale });
            if (result.Succeeded)
            {
                marked++;
            }
            else
            {
                failures.Add($"{key} ({locale}): {result.ErrorMessage}");
            }
        }

        return new MarkForRedraftOutcome
        {
            MarkedCount = marked,
            GlossaryChanged = TryAddGlossaryLine(catalog, request.GlossaryLine),
            FailureMessages = failures
        };
    }

    private static bool TryAddGlossaryLine(Catalog catalog, string? line)
    {
        var addition = line?.Trim();
        if (string.IsNullOrEmpty(addition))
        {
            return false;
        }

        var existing = catalog.Glossary?.Split('\n').Select(item => item.Trim()) ?? [];
        if (existing.Contains(addition, StringComparer.Ordinal))
        {
            return false;
        }

        catalog.SetDraftGuidance(
            catalog.ProjectContext,
            catalog.Glossary is null ? addition : $"{catalog.Glossary}\n{addition}");
        return true;
    }
}
