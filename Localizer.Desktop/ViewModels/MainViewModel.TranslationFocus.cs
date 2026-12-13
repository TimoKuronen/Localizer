using CommunityToolkit.Mvvm.Input;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    /// <summary>
    /// Raised when the view should move keyboard focus into a translation text box.
    /// </summary>
    public event EventHandler? TranslationEditRequested;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private void EditTranslation() => TranslationEditRequested?.Invoke(this, EventArgs.Empty);
}
