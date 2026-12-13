using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Syntax;

namespace Localizer.Desktop.ViewModels;

public partial class NewCatalogViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string CatalogId { get; set; } = "catalog";

    [ObservableProperty]
    public partial string SourceLocale { get; set; } = "en";

    [ObservableProperty]
    public partial string RequiredLocalesText { get; set; } = "es";

    [ObservableProperty]
    public partial bool UseCompositeSyntax { get; set; }

    public CreateCatalogRequest ToRequest() => new()
    {
        CatalogId = CatalogId.Trim(),
        SourceLocale = SourceLocale.Trim(),
        RequiredLocales = LocaleList.Split(RequiredLocalesText),
        DefaultSyntaxProfile = UseCompositeSyntax ? MessageSyntaxProfile.Composite : MessageSyntaxProfile.Plain
    };
}
