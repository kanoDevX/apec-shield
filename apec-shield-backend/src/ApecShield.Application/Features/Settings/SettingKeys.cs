namespace ApecShield.Application.Features.Settings;

/// <summary>Keys of the system settings (F17) and their definitions.</summary>
public static class SettingKeys
{
    public const string CollegeName = "College.Name";
    public const string CollegeShortName = "College.ShortName";
    public const string CollegeLegalName = "College.LegalName";
    public const string CollegeAddress = "College.Address";
    public const string CollegeBin = "College.Bin";
    public const string CollegeContactEmail = "College.ContactEmail";
    public const string CollegeContactPhone = "College.ContactPhone";
    public const string CollegeDataProtectionContact = "College.DataProtectionContact";
    public const string CollegeDpoName = "College.DpoName";
    public const string CollegeDpoEmail = "College.DpoEmail";
    public const string CollegeSupportEmail = "College.SupportEmail";
    public const string CollegeLogoFileId = "College.LogoFileId";
    public const string CollegeTimeZone = "College.TimeZone";
    public const string GradingDefaultScaleId = "Grading.DefaultScaleId";
    public const string RetentionExamEvidenceYears = "Retention.ExamEvidenceYears";
    public const string RetentionNotificationDays = "Retention.NotificationDays";
    public const string RetentionDeactivatedAccountYears = "Retention.DeactivatedAccountYears";
    public const string AiEnabled = "Ai.Enabled";
    public const string AiDailyQuotaPerTeacher = "Ai.DailyQuotaPerTeacher";
    public const string ExamDefaultHeartbeatTimeout = "Exam.DefaultHeartbeatTimeout";
    public const string PrivacyPolicyVersion = "Privacy.PolicyVersion";
    public const string TermsVersion = "Terms.Version";
    public const string CookiesVersion = "Cookies.Version";
    public const string DataRequestDueWorkingDays = "Privacy.DataRequestDueWorkingDays";
    public const string EmailEnabled = "Email.Enabled";

    public static IReadOnlyList<SettingDefinition> All { get; } =
    [
        new(CollegeName, SettingKind.Text, string.Empty, IsPublic: true),
        new(CollegeShortName, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 50),
        new(CollegeLegalName, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 300),
        new(CollegeAddress, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 500),
        new(CollegeBin, SettingKind.Bin, string.Empty, IsPublic: true, MaxLength: 12),
        new(CollegeContactEmail, SettingKind.Email, string.Empty, IsPublic: true),
        new(CollegeContactPhone, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 50),
        new(CollegeDataProtectionContact, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 300),
        new(CollegeDpoName, SettingKind.Text, string.Empty, IsPublic: true, MaxLength: 200),
        new(CollegeDpoEmail, SettingKind.Email, string.Empty, IsPublic: true),
        new(CollegeSupportEmail, SettingKind.Email, string.Empty, IsPublic: true),
        new(CollegeLogoFileId, SettingKind.Id, string.Empty, IsPublic: true),
        new(CollegeTimeZone, SettingKind.TimeZone, string.Empty, IsPublic: true),
        new(GradingDefaultScaleId, SettingKind.Id, string.Empty),
        new(RetentionExamEvidenceYears, SettingKind.Number, "3", 1, 10),
        new(RetentionNotificationDays, SettingKind.Number, "180", 7, 3650),
        new(RetentionDeactivatedAccountYears, SettingKind.Number, "5", 1, 50),
        new(AiEnabled, SettingKind.Boolean, "true"),
        new(AiDailyQuotaPerTeacher, SettingKind.Number, string.Empty, 0, 10_000),
        new(ExamDefaultHeartbeatTimeout, SettingKind.Number, string.Empty, 15, 600),
        new(PrivacyPolicyVersion, SettingKind.Number, "0", 0, 10_000, IsPublic: true),
        new(TermsVersion, SettingKind.Number, "0", 0, 10_000, IsPublic: true),
        new(CookiesVersion, SettingKind.Number, "0", 0, 10_000, IsPublic: true),
        new(DataRequestDueWorkingDays, SettingKind.Number, "10", 1, 90),
        new(EmailEnabled, SettingKind.Boolean, "false"),
    ];

    /// <summary>
    /// Business details that must be entered before go-live (spec §14 #16): a warning is logged at start-up and shown on the
    /// Admin dashboard while any is empty.
    /// </summary>
    public static IReadOnlyList<string> RequiredBusinessDetails { get; } =
    [
        CollegeLegalName, CollegeAddress, CollegeBin, CollegeContactEmail, CollegeContactPhone, CollegeDpoName, CollegeDpoEmail,
        CollegeSupportEmail,
    ];

    public static SettingDefinition? Find(string key) => All.FirstOrDefault(d => string.Equals(d.Key, key, StringComparison.Ordinal));
}
