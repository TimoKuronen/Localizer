using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// The main window: its title, the help windows and the parts that make up the workspace.
/// </summary>
public partial class MainViewModel : ViewModelBase
{
    private readonly IMessageWindows _messages;

    public MainViewModel(
        CatalogDocumentViewModel document,
        CatalogCommandsViewModel commands,
        DraftingViewModel drafting,
        ReviewViewModel review,
        SearchViewModel search,
        ExchangeViewModel exchange,
        IMessageWindows messages)
    {
        Document = document;
        Commands = commands;
        Drafting = drafting;
        Review = review;
        Search = search;
        Exchange = exchange;
        _messages = messages;

        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.HasUnsavedChanges))
            {
                UpdateWindowTitle();
            }
        };
    }

    public ActivityViewModel Activity => Document.Activity;

    public CatalogDocumentViewModel Document { get; }

    public CatalogCommandsViewModel Commands { get; }

    public DraftingViewModel Drafting { get; }

    public ReviewViewModel Review { get; }

    public SearchViewModel Search { get; }

    public ExchangeViewModel Exchange { get; }

    [ObservableProperty]
    public partial string WindowTitle { get; set; } = AppVersion.ProductName;

    [RelayCommand]
    private Task ShowKeyboardShortcutsAsync() =>
        _messages.ShowShortcutsAsync(KeyboardShortcuts.All);

    [RelayCommand]
    private Task ShowWorkflowGuideAsync() =>
        _messages.ShowWorkflowGuideAsync(WorkflowGuide.All);

    private void UpdateWindowTitle()
    {
        if (Document.Session.Catalog is null)
        {
            WindowTitle = AppVersion.ProductName;
            return;
        }

        var name = Document.Session.Path ?? $"{Document.Session.Catalog.CatalogId.Value} (unsaved)";
        var title = $"{AppVersion.ProductName} - {name}";
        WindowTitle = Document.HasUnsavedChanges ? $"{title}*" : title;
    }
}
