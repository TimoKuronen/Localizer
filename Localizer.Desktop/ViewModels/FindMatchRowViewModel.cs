using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Lifecycle;

namespace Localizer.Desktop.ViewModels;

public partial class FindMatchRowViewModel : ViewModelBase
{
    public FindMatchRowViewModel(SourceMatch match)
    {
        Match = match ?? throw new ArgumentNullException(nameof(match));
        IsSelected = CanSelect;
    }

    public SourceMatch Match { get; }

    /// <summary>
    /// Only Draft and Approved translations can still be marked Stale.
    /// </summary>
    public bool CanSelect =>
        Match.Status is TranslationEffectiveStatus.Draft or TranslationEffectiveStatus.Approved;

    public string Heading => $"{Match.Key}  [{Match.Locale}: {Match.Status}]";

    public string SourceLine => $"Source: {Match.SourceText}";

    public string TranslationLine => $"Translation: {Match.Translation ?? "(none)"}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
