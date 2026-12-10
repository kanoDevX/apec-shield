namespace ApecShield.Application.Common.Auditing;

/// <summary>Stable audit action codes.</summary>
public static class AuditActions
{
    public const string LoginSucceeded = "LOGIN_SUCCEEDED";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string AccountLockedOut = "ACCOUNT_LOCKED_OUT";
    public const string MfaEnabled = "MFA_ENABLED";
    public const string MfaReset = "MFA_RESET";
    public const string MfaFailed = "MFA_FAILED";
    public const string RecoveryCodeUsed = "MFA_RECOVERY_CODE_USED";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string PasswordReset = "PASSWORD_RESET";
    public const string RefreshTokenReuse = "REFRESH_TOKEN_REUSE";
    public const string Logout = "LOGOUT";
    public const string AdminBootstrapped = "ADMIN_BOOTSTRAPPED";
    public const string UserCreated = "USER_CREATED";
    public const string UserUpdated = "USER_UPDATED";
    public const string UserDeactivated = "USER_DEACTIVATED";
    public const string UserReactivated = "USER_REACTIVATED";
    public const string UserUnlocked = "USER_UNLOCKED";
    public const string StudentsBulkImported = "STUDENTS_BULK_IMPORTED";
    public const string GroupCreated = "GROUP_CREATED";
    public const string GroupUpdated = "GROUP_UPDATED";
    public const string GroupArchived = "GROUP_ARCHIVED";
    public const string GroupMembersChanged = "GROUP_MEMBERS_CHANGED";
    public const string ModuleOwnershipTransferred = "MODULE_OWNERSHIP_TRANSFERRED";

    // Content (teacher)
    public const string ModuleCreated = "MODULE_CREATED";
    public const string ModuleArchived = "MODULE_ARCHIVED";
    public const string ModuleDeleted = "MODULE_DELETED";
    public const string ModuleStudentsAssigned = "MODULE_STUDENTS_ASSIGNED";
    public const string ModuleGroupSynced = "MODULE_GROUP_SYNCED";
    public const string ModuleStudentRemoved = "MODULE_STUDENT_REMOVED";
    public const string TestCreated = "TEST_CREATED";
    public const string TestSettingsChanged = "TEST_SETTINGS_CHANGED";
    public const string TestPublished = "TEST_PUBLISHED";
    public const string TestUnpublished = "TEST_UNPUBLISHED";
    public const string TestClosed = "TEST_CLOSED";
    public const string TestReopened = "TEST_REOPENED";
    public const string TestArchived = "TEST_ARCHIVED";
    public const string TestDuplicated = "TEST_DUPLICATED";
    public const string QuestionsImported = "QUESTIONS_IMPORTED";
    public const string FileUploaded = "FILE_UPLOADED";

    // Exam engine
    public const string AttemptStarted = "ATTEMPT_STARTED";
    public const string AttemptResumed = "ATTEMPT_RESUMED";
    public const string AttemptSubmitted = "ATTEMPT_SUBMITTED";
    public const string AttemptAutoSubmitted = "ATTEMPT_AUTO_SUBMITTED";
    public const string AttemptTerminated = "ATTEMPT_TERMINATED";
    public const string AttemptConnectionLost = "ATTEMPT_CONNECTION_LOST";
    public const string AttemptWarningIssued = "ATTEMPT_WARNING_ISSUED";

    // Teacher results and live controls
    public const string AttemptForceEnded = "ATTEMPT_FORCE_ENDED";
    public const string AttemptRestored = "ATTEMPT_RESTORED";
    public const string AttemptTimeAdded = "ATTEMPT_TIME_ADDED";
    public const string AttemptGraded = "ATTEMPT_GRADED";
    public const string AttemptIntegrityReviewed = "ATTEMPT_INTEGRITY_REVIEWED";
    public const string TestRegraded = "TEST_REGRADED";
    public const string TestResultsExported = "TEST_RESULTS_EXPORTED";

    // AI gateway
    public const string AiImportRequested = "AI_IMPORT_REQUESTED";
    public const string AiAnalysisRequested = "AI_ANALYSIS_REQUESTED";
    public const string AiRequested = "AI_REQUESTED";
    public const string AiTranslationApplied = "AI_TRANSLATION_APPLIED";
    public const string EssaySuggestionAccepted = "ESSAY_SUGGESTION_ACCEPTED";
    public const string AiJobCompleted = "AI_JOB_COMPLETED";
    public const string AiJobFailed = "AI_JOB_FAILED";

    // Question bank
    public const string BankCategoryCreated = "BANK_CATEGORY_CREATED";
    public const string BankCategoryChanged = "BANK_CATEGORY_CHANGED";
    public const string BankCategoryMoved = "BANK_CATEGORY_MOVED";
    public const string BankCategoryDeleted = "BANK_CATEGORY_DELETED";
    public const string BankShared = "BANK_SHARED";
    public const string BankUnshared = "BANK_UNSHARED";
    public const string BankQuestionCreated = "BANK_QUESTION_CREATED";
    public const string BankQuestionRevised = "BANK_QUESTION_REVISED";
    public const string BankQuestionsBulkChanged = "BANK_QUESTIONS_BULK_CHANGED";
    public const string BankImported = "BANK_IMPORTED";
    public const string BankExported = "BANK_EXPORTED";
    public const string TestQuestionsAddedFromBank = "TEST_QUESTIONS_ADDED_FROM_BANK";
    public const string TestQuestionUpdatedFromBank = "TEST_QUESTION_UPDATED_FROM_BANK";
    public const string TestDrawRulesChanged = "TEST_DRAW_RULES_CHANGED";

    // Classroom sessions, networks, accommodations and overrides
    public const string NetworkCreated = "NETWORK_CREATED";
    public const string NetworkUpdated = "NETWORK_UPDATED";
    public const string NetworkDeleted = "NETWORK_DELETED";
    public const string SessionCreated = "SESSION_CREATED";
    public const string SessionJoined = "SESSION_JOINED";
    public const string SessionPinFailed = "SESSION_PIN_FAILED";
    public const string SessionStarted = "SESSION_STARTED";
    public const string SessionPaused = "SESSION_PAUSED";
    public const string SessionResumed = "SESSION_RESUMED";
    public const string SessionClosed = "SESSION_CLOSED";
    public const string SessionParticipantKicked = "SESSION_PARTICIPANT_KICKED";
    public const string AttemptPaused = "ATTEMPT_PAUSED";
    public const string AttemptUnpaused = "ATTEMPT_UNPAUSED";
    public const string AccommodationSet = "ACCOMMODATION_SET";
    public const string AccommodationRemoved = "ACCOMMODATION_REMOVED";
    public const string TestOverrideCreated = "TEST_OVERRIDE_CREATED";
    public const string TestOverrideUpdated = "TEST_OVERRIDE_UPDATED";
    public const string TestOverrideDeleted = "TEST_OVERRIDE_DELETED";

    // Gradebook, documents, appeals, semesters and co-teachers
    public const string AcademicYearCreated = "ACADEMIC_YEAR_CREATED";
    public const string AcademicYearUpdated = "ACADEMIC_YEAR_UPDATED";
    public const string AcademicYearDeleted = "ACADEMIC_YEAR_DELETED";
    public const string SemesterCreated = "SEMESTER_CREATED";
    public const string SemesterUpdated = "SEMESTER_UPDATED";
    public const string SemesterDeleted = "SEMESTER_DELETED";
    public const string SemesterArchived = "SEMESTER_ARCHIVED";
    public const string CollaboratorAdded = "COLLABORATOR_ADDED";
    public const string CollaboratorRoleChanged = "COLLABORATOR_ROLE_CHANGED";
    public const string CollaboratorRemoved = "COLLABORATOR_REMOVED";
    public const string GradingScaleCreated = "GRADING_SCALE_CREATED";
    public const string GradingScaleUpdated = "GRADING_SCALE_UPDATED";
    public const string GradingScaleDeleted = "GRADING_SCALE_DELETED";
    public const string GradebookItemsChanged = "GRADEBOOK_ITEMS_CHANGED";
    public const string GradeAdjusted = "GRADE_ADJUSTED";
    public const string GradeAdjustmentRemoved = "GRADE_ADJUSTMENT_REMOVED";
    public const string GradesPublished = "GRADES_PUBLISHED";
    public const string GradesUnpublished = "GRADES_UNPUBLISHED";
    public const string GradebookExported = "GRADEBOOK_EXPORTED";
    public const string DocumentIssued = "DOCUMENT_ISSUED";
    public const string AppealCreated = "APPEAL_CREATED";
    public const string AppealResolved = "APPEAL_RESOLVED";
    public const string AppealAcceptedForAll = "APPEAL_ACCEPTED_FOR_ALL";

    // Settings, feature flags and compliance
    public const string SettingChanged = "SETTING_CHANGED";
    public const string FeatureFlagChanged = "FEATURE_FLAG_CHANGED";
    public const string ConsentAccepted = "CONSENT_ACCEPTED";
    public const string LegalDocumentSaved = "LEGAL_DOCUMENT_SAVED";
    public const string LegalDocumentPublished = "LEGAL_DOCUMENT_PUBLISHED";
    public const string GuardianConsentRecorded = "GUARDIAN_CONSENT_RECORDED";
    public const string GuardianConsentRevoked = "GUARDIAN_CONSENT_REVOKED";
    public const string GuardianConsentImported = "GUARDIAN_CONSENT_IMPORTED";
    public const string LoginBlockedGuardianConsent = "LOGIN_BLOCKED_GUARDIAN_CONSENT";
    public const string EmailUnsubscribed = "EMAIL_UNSUBSCRIBED";
    public const string EmailTestSent = "EMAIL_TEST_SENT";
    public const string EmailTestFailed = "EMAIL_TEST_FAILED";
    public const string DataRequestCreated = "DATA_REQUEST_CREATED";
    public const string DataRequestProcessed = "DATA_REQUEST_PROCESSED";
    public const string DataRequestRejected = "DATA_REQUEST_REJECTED";
    public const string DataExportDownloaded = "DATA_EXPORT_DOWNLOADED";

    /// <summary>Someone opened another person's results (attempt review) (access accountability).</summary>
    public const string ResultViewed = "RESULT_VIEWED";

    /// <summary>Someone opened an AI integrity (incident) report about a student.</summary>
    public const string IncidentReportViewed = "INCIDENT_REPORT_VIEWED";
}
