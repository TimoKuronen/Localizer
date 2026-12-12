using Localizer.Core.Errors;

namespace Localizer.Application.UseCases;

public static class UseCaseErrorCodes
{
    public const string InvalidArgument = "usecase.invalid_argument";
    public const string EntryNotFound = DomainErrorCodes.EntryNotFound;
    public const string LocaleNotRequired = DomainErrorCodes.LocaleNotRequired;
    public const string TranslationNotFound = DomainErrorCodes.TranslationNotFound;
    public const string TranslationNotDraft = DomainErrorCodes.TranslationNotDraft;
    public const string TranslationNotStale = DomainErrorCodes.TranslationNotStale;
    public const string TranslationNotApproved = "translation.not_approved";
    public const string ValidationBlocked = DomainErrorCodes.ValidationBlocked;
    public const string ImportLocaleMismatch = "import.locale_mismatch";
    public const string ImportSourceEmpty = "import.source_empty";
    public const string ProjectFolderNotConfigured = "project.folder_not_configured";
    public const string ProjectFileNotFound = "project.file_not_found";
    public const string DraftProviderFailed = "draft.provider_failed";
    public const string DraftProviderInvalidResponse = "draft.provider_invalid_response";
}
