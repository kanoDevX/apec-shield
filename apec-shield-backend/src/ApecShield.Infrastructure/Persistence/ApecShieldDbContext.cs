using ApecShield.Domain.Academic;
using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Compliance;
using ApecShield.Domain.Documents;
using ApecShield.Domain.Files;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Integrity;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Networks;
using ApecShield.Domain.Notifications;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Security;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Settings;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context. Row-level security in SQL Server filters every query by the session
/// context set by <see cref="Interceptors.SessionContextConnectionInterceptor"/>.
/// </summary>
public sealed class ApecShieldDbContext(DbContextOptions<ApecShieldDbContext> options)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();

    public DbSet<Module> Modules => Set<Module>();

    public DbSet<ModuleStudent> ModuleStudents => Set<ModuleStudent>();

    public DbSet<Test> Tests => Set<Test>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    public DbSet<Attempt> Attempts => Set<Attempt>();

    public DbSet<AttemptQuestion> AttemptQuestions => Set<AttemptQuestion>();

    public DbSet<QuestionVisit> QuestionVisits => Set<QuestionVisit>();

    public DbSet<ViolationEvent> ViolationEvents => Set<ViolationEvent>();

    public DbSet<AccessRestoration> AccessRestorations => Set<AccessRestoration>();

    public DbSet<TestStudentOverride> TestStudentOverrides => Set<TestStudentOverride>();

    public DbSet<TestOverride> TestOverrides => Set<TestOverride>();

    public DbSet<TestAllowedNetwork> TestAllowedNetworks => Set<TestAllowedNetwork>();

    public DbSet<NamedNetwork> NamedNetworks => Set<NamedNetwork>();

    public DbSet<ExamSession> ExamSessions => Set<ExamSession>();

    public DbSet<ExamSessionParticipant> ExamSessionParticipants => Set<ExamSessionParticipant>();

    public DbSet<StudentAccommodation> StudentAccommodations => Set<StudentAccommodation>();

    public DbSet<IntegrityReport> IntegrityReports => Set<IntegrityReport>();

    public DbSet<QualityReport> QualityReports => Set<QualityReport>();

    public DbSet<EssaySuggestion> EssaySuggestions => Set<EssaySuggestion>();

    public DbSet<AiJob> AiJobs => Set<AiJob>();

    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();

    public DbSet<TestDrawRule> TestDrawRules => Set<TestDrawRule>();

    public DbSet<QuestionBankCategory> QuestionBankCategories => Set<QuestionBankCategory>();

    public DbSet<BankQuestion> BankQuestions => Set<BankQuestion>();

    public DbSet<BankQuestionVersion> BankQuestionVersions => Set<BankQuestionVersion>();

    public DbSet<BankShare> BankShares => Set<BankShare>();

    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();

    public DbSet<Semester> Semesters => Set<Semester>();

    public DbSet<ModuleCollaborator> ModuleCollaborators => Set<ModuleCollaborator>();

    public DbSet<GradingScale> GradingScales => Set<GradingScale>();

    public DbSet<GradebookItem> GradebookItems => Set<GradebookItem>();

    public DbSet<GradeAdjustment> GradeAdjustments => Set<GradeAdjustment>();

    public DbSet<Appeal> Appeals => Set<Appeal>();

    public DbSet<IssuedDocument> IssuedDocuments => Set<IssuedDocument>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();

    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();

    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    public DbSet<DataRequest> DataRequests => Set<DataRequest>();

    public DbSet<GuardianConsent> GuardianConsents => Set<GuardianConsent>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApecShieldDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Enums are stored as readable strings; renaming an enum member therefore needs a data migration.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32).AreUnicode(false);

        // datetimeoffset(3): millisecond precision is enough and keeps rows small. Values are always UTC.
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(3);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
    }
}
