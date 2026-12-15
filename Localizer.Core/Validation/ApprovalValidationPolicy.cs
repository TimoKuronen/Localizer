using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Core.Validation;

/// <summary>
/// Decides whether one translation is eligible for explicit human approval.
/// Approval is blocked when any Error-level validation finding exists for that entry and locale.
/// </summary>
public static class ApprovalValidationPolicy
{
    public static ValidationResult Evaluate(
        Catalog catalog,
        CatalogEntry entry,
        Locale locale) =>
        CatalogValidator.ValidateTranslation(catalog, entry, locale);
}
