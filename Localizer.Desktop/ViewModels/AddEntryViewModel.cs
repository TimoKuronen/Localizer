using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;

namespace Localizer.Desktop.ViewModels;

public partial class AddEntryViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Key { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SourceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeveloperNotes { get; set; } = string.Empty;

    public AddCatalogEntryRequest ToRequest() => new()
    {
        Key = Key.Trim(),
        SourceText = SourceText,
        DeveloperNotes = string.IsNullOrWhiteSpace(DeveloperNotes) ? null : DeveloperNotes.Trim()
    };
}
