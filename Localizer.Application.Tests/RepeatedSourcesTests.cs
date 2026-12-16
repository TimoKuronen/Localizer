using Localizer.Application.UseCases;
using Localizer.Core.Identity;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class RepeatedSourcesTests
{
    [Test]
    public void CountByEntry_GroupsEqualSourcesIgnoringNewlineStyle()
    {
        var catalog = TestCatalogs.Create();
        TestCatalogs.AddEntry(catalog, "a", "One\r\nTwo");
        TestCatalogs.AddEntry(catalog, "b", "One\nTwo");
        TestCatalogs.AddEntry(catalog, "c", "Three");

        var counts = RepeatedSources.CountByEntry(catalog);

        Assert.That(counts[EntryKey.Create("a")], Is.EqualTo(2));
        Assert.That(counts[EntryKey.Create("b")], Is.EqualTo(2));
        Assert.That(counts[EntryKey.Create("c")], Is.EqualTo(1));
    }

    [Test]
    public void IsSameSource_RequiresTheSameEffectiveSyntaxProfile()
    {
        var catalog = TestCatalogs.Create();
        TestCatalogs.AddEntry(catalog, "a", "Score {0}");
        TestCatalogs.AddEntry(catalog, "b", "Score {0}");
        var a = catalog.GetEntry(EntryKey.Create("a"));
        var b = catalog.GetEntry(EntryKey.Create("b"));
        Assert.That(RepeatedSources.IsSameSource(catalog, a, b), Is.True);

        catalog.ReplaceEntry(b with { SyntaxProfileOverride = MessageSyntaxProfile.Composite });

        Assert.That(RepeatedSources.IsSameSource(catalog, a, catalog.GetEntry(b.Key)), Is.False);
    }
}
