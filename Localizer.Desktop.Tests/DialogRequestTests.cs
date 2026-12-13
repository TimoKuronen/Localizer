using Localizer.Core.Syntax;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Tests;

public sealed class DialogRequestTests
{
    [Test]
    public void NewCatalog_SplitsLocalesAndTrimsIdentifiers()
    {
        var model = new NewCatalogViewModel
        {
            CatalogId = " game ",
            SourceLocale = " en ",
            RequiredLocalesText = "es, fi;de  fr",
            UseCompositeSyntax = true
        };

        var request = model.ToRequest();

        Assert.Multiple(() =>
        {
            Assert.That(request.CatalogId, Is.EqualTo("game"));
            Assert.That(request.SourceLocale, Is.EqualTo("en"));
            Assert.That(request.RequiredLocales, Is.EqualTo(new[] { "es", "fi", "de", "fr" }));
            Assert.That(request.DefaultSyntaxProfile, Is.EqualTo(MessageSyntaxProfile.Composite));
        });
    }

    [Test]
    public void AddEntry_BlankNotes_AreAbsent()
    {
        var model = new AddEntryViewModel { Key = " menu.play ", SourceText = " Play ", DeveloperNotes = "  " };

        var request = model.ToRequest();

        Assert.Multiple(() =>
        {
            Assert.That(request.Key, Is.EqualTo("menu.play"));
            Assert.That(request.SourceText, Is.EqualTo(" Play "));
            Assert.That(request.DeveloperNotes, Is.Null);
        });
    }

    [Test]
    public void ProjectFolder_TrimsFileNamesAndKeepsTheCatalogId()
    {
        var model = new ProjectFolderViewModel("folder", [], " UI.csv ", " Out.csv ");

        var binding = model.ToBinding("game");

        Assert.Multiple(() =>
        {
            Assert.That(binding!.CatalogId, Is.EqualTo("game"));
            Assert.That(binding.FolderPath, Is.EqualTo("folder"));
            Assert.That(binding.ImportFileName, Is.EqualTo("UI.csv"));
            Assert.That(binding.ExportFileName, Is.EqualTo("Out.csv"));
        });
    }

    [Test]
    public void ProjectFolder_WithoutAFileName_HasNoBinding()
    {
        var model = new ProjectFolderViewModel("folder", [], null, null);

        Assert.That(model.ToBinding(null), Is.Null);
    }
}
