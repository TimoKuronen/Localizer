using Localizer.Core.Catalogs;
using Localizer.Core.Errors;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Core.Tests;

public sealed class CatalogLifecycleTests
{
    private static readonly EntryKey Key = EntryKey.Create("ui.score");
    private static readonly Locale Spanish = Locale.Create("es");

    [Test]
    public void SetDraft_StoresADraftBasedOnTheCurrentInputs()
    {
        var catalog = CreateCatalog();

        catalog.SetDraft(Key, Spanish, "Puntos {0}", Human());

        Assert.That(Status(catalog), Is.EqualTo(TranslationEffectiveStatus.Draft));
    }

    [Test]
    public void Approve_ValidDraft_BecomesApproved()
    {
        var catalog = CreateCatalog();
        catalog.SetDraft(Key, Spanish, "Puntos {0}", Human());

        catalog.Approve(Key, Spanish);

        Assert.That(Status(catalog), Is.EqualTo(TranslationEffectiveStatus.Approved));
    }

    [Test]
    public void Approve_BlockedByValidation_LeavesTheDraft()
    {
        var catalog = CreateCatalog();
        catalog.SetDraft(Key, Spanish, "Puntos", Human());

        var exception = Assert.Throws<DomainValidationException>(() => catalog.Approve(Key, Spanish));

        Assert.That(exception!.Code, Is.EqualTo(DomainErrorCodes.ValidationBlocked));
        Assert.That(Status(catalog), Is.EqualTo(TranslationEffectiveStatus.Draft));
    }

    [Test]
    public void ReplaceEntry_WithAnInvalidApprovedTranslation_IsRefused()
    {
        var catalog = CreateCatalog();
        var entry = catalog.GetEntry(Key);
        var invalid = entry with
        {
            Translations = new Dictionary<Locale, Translation>
            {
                [Spanish] = new Translation
                {
                    Text = "Puntos",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = catalog.GetCurrentFingerprint(entry),
                    Provenance = Human()
                }
            }
        };

        var exception = Assert.Throws<DomainValidationException>(() => catalog.ReplaceEntry(invalid));

        Assert.That(exception!.Code, Is.EqualTo(DomainErrorCodes.ValidationBlocked));
        Assert.That(catalog.GetEntry(Key).Translations, Is.Empty);
    }

    [Test]
    public void Invalidate_ThenApproveStale_ReturnsToApproved()
    {
        var catalog = CreateCatalog();
        catalog.SetDraft(Key, Spanish, "Puntos {0}", Human());
        catalog.Approve(Key, Spanish);

        catalog.Invalidate(Key, Spanish);
        var invalidated = Status(catalog);
        catalog.ApproveStale(Key, Spanish);

        Assert.Multiple(() =>
        {
            Assert.That(invalidated, Is.EqualTo(TranslationEffectiveStatus.Stale));
            Assert.That(Status(catalog), Is.EqualTo(TranslationEffectiveStatus.Approved));
        });
    }

    private static Catalog CreateCatalog()
    {
        var catalog = new Catalog(
            schemaVersion: 1,
            catalogId: CatalogId.Create("runner-game"),
            sourceLocale: Locale.Create("en"),
            requiredLocales: [Spanish],
            defaultSyntaxProfile: MessageSyntaxProfile.Composite);
        catalog.AddEntry(new CatalogEntry { Key = Key, SourceText = "Score {0}" });
        return catalog;
    }

    private static TranslationEffectiveStatus Status(Catalog catalog) =>
        catalog.GetEffectiveStatus(catalog.GetEntry(Key), Spanish);

    private static TranslationProvenance Human() => new() { Origin = TranslationOrigin.Human };
}
