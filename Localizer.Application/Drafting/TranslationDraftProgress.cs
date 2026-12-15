namespace Localizer.Application.Drafting;

/// <summary>
/// Completed counts every attempted item, whether it produced a draft or a failure.
/// </summary>
public sealed record TranslationDraftProgress(int Completed, int Total);
