using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Academic;
using ApecShield.Application.Features.Accommodations;
using ApecShield.Application.Features.Admin.Audit;
using ApecShield.Application.Features.Admin.BulkImport;
using ApecShield.Application.Features.Admin.Groups;
using ApecShield.Application.Features.Admin.Modules;
using ApecShield.Application.Features.Admin.Overview;
using ApecShield.Application.Features.Admin.Users;
using ApecShield.Application.Features.Appeals;
using ApecShield.Application.Features.Auth;
using ApecShield.Application.Features.Bank;
using ApecShield.Application.Features.Collaborators;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Documents;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Export;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Application.Features.Interop;
using ApecShield.Application.Features.Modules;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Networks;
using ApecShield.Application.Features.Notifications;
using ApecShield.Application.Features.Overrides;
using ApecShield.Application.Features.Questions;
using ApecShield.Application.Features.Results;
using ApecShield.Application.Features.Sessions;
using ApecShield.Application.Features.Settings;
using ApecShield.Application.Features.Setup;
using ApecShield.Application.Features.Statistics;
using ApecShield.Application.Features.StudentResults;
using ApecShield.Application.Features.Tests;
using ApecShield.Infrastructure.Academic;
using ApecShield.Infrastructure.Access;
using ApecShield.Infrastructure.Admin;
using ApecShield.Infrastructure.Admin.BulkImport;
using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Appeals;
using ApecShield.Infrastructure.Auditing;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Compliance;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Documents;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Files;
using ApecShield.Infrastructure.Gradebook;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Mfa;
using ApecShield.Infrastructure.Identity.Passwords;
using ApecShield.Infrastructure.Identity.Services;
using ApecShield.Infrastructure.Identity.Tokens;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.Aiken;
using ApecShield.Infrastructure.Interop.ApecJson;
using ApecShield.Infrastructure.Interop.Gift;
using ApecShield.Infrastructure.Interop.Moodle;
using ApecShield.Infrastructure.Interop.Qti;
using ApecShield.Infrastructure.Notifications;
using ApecShield.Infrastructure.Notifications.Email;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Interceptors;
using ApecShield.Infrastructure.Persistence.Security;
using ApecShield.Infrastructure.Persistence.Seeding;
using ApecShield.Infrastructure.Results;
using ApecShield.Infrastructure.Retention;
using ApecShield.Infrastructure.Security;
using ApecShield.Infrastructure.Sessions;
using ApecShield.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace ApecShield.Infrastructure;

/// <summary>Registers infrastructure services (persistence, security, storage, external clients).</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "ApecShield";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SeedOptions>().Bind(configuration.GetSection(SeedOptions.SectionName));

        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SecurityOptions>()
            .Bind(configuration.GetSection(SecurityOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SecurityOptions>, SecurityOptionsValidator>();

        services.AddOptions<RetentionOptions>()
            .Bind(configuration.GetSection(RetentionOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<DataRetentionJob>();
        services.AddHostedService<DataRetentionService>();

        services.AddPersistence(configuration);
        services.AddIdentityStore();
        services.AddAuthServices();
        services.AddAdminServices();
        services.AddContentServices();
        services.AddExamServices();
        services.AddResultsServices();
        services.AddAiGateway(configuration);
        services.AddPlatformServices(configuration);

        return services;
    }

    /// <summary>Notifications (outbox, in-app, e-mail), settings and feature flags, consent and data requests.</summary>
    private static void AddPlatformServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<NotificationOptions>().Bind(configuration.GetSection(NotificationOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SmtpOptions>().Bind(configuration.GetSection(SmtpOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<SmtpOptions>, SmtpOptionsValidator>();
        services.AddOptions<SettingsOptions>().Bind(configuration.GetSection(SettingsOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddSingleton<SettingsCache>();
        services.AddSingleton<ISystemSettings, SystemSettings>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddSingleton<IFeatureDefinitionProvider, DatabaseFeatureDefinitionProvider>();
        services.AddFeatureManagement();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();

        services.AddScoped<INotificationPublisher, OutboxNotificationPublisher>();
        services.AddScoped<NotificationRecipients>();
        services.AddScoped<INotificationChannel, InAppNotificationChannel>();
        services.AddScoped<INotificationChannel, EmailNotificationChannel>();
        services.TryAddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IEmailTestService, EmailTestService>();
        services.AddSingleton<UnsubscribeTokens>();
        services.AddScoped<IEmailUnsubscribeService, EmailUnsubscribeService>();
        services.TryAddSingleton<INotificationRealtime, NullNotificationRealtime>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService<OutboxDispatcherService>();

        services.AddScoped<IConsentService, ConsentService>();
        services.AddScoped<ILegalDocumentService, LegalDocumentService>();
        services.AddScoped<IGuardianConsentService, GuardianConsentService>();
        services.AddScoped<AccountEraser>();
        services.AddScoped<PersonalDataExporter>();
        services.AddScoped<IDataRequestService, DataRequestService>();
    }

    private static void AddAuthServices(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("ApecShield");
        services.AddMemoryCache();
        services.AddSingleton<IClientHasher, HmacClientHasher>();
        services.AddSingleton<LoginThrottle>();
        services.AddSingleton<AccessTokenIssuer>();
        services.AddSingleton<MfaTicketProtector>();
        services.AddSingleton<TemporaryPasswordHasher>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<MfaStore>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ISetupService, SetupService>();
        services.AddHostedService<AdminPresenceCheck>();
        services.AddHostedService<Compliance.Legal.LegalStartupService>();
    }

    private static void AddAdminServices(this IServiceCollection services)
    {
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminGroupService, AdminGroupService>();
        services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();
        services.AddScoped<IModuleTransferService, ModuleTransferService>();
        services.AddScoped<IAdminOverviewService, AdminOverviewService>();
        services.AddScoped<IBulkStudentImportService, BulkStudentImportService>();
    }

    private static void AddContentServices(this IServiceCollection services)
    {
        services.AddSingleton<IRichTextSanitizer, HtmlRichTextSanitizer>();
        services.AddSingleton<IAccessCodeHasher, AccessCodeHasher>();
        services.AddSingleton<IFileStorage, LocalDiskFileStorage>();
        services.AddScoped<ModuleAccess>();
        services.AddScoped<IModuleAccessPolicy, ModuleAccessPolicy>();
        services.AddScoped<SemesterResolver>();
        services.AddScoped<OwnedContent>();
        services.AddScoped<QuestionMapper>();
        services.AddAcademicServices();
        services.AddScoped<IModuleService, ModuleService>();
        services.AddScoped<IStudentDirectory, StudentDirectory>();
        services.AddScoped<ITestService, TestService>();
        services.AddScoped<ITeacherOverviewService, TeacherOverviewService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IQuestionImageService, QuestionImageService>();
        services.AddScoped<ImageAccess>();
        services.AddBankServices();
    }

    /// <summary>Semesters, co-teachers, gradebook, appeals and official documents.</summary>
    private static void AddAcademicServices(this IServiceCollection services)
    {
        services.AddScoped<IAcademicService, AcademicService>();
        services.AddScoped<IModuleCollaboratorService, ModuleCollaboratorService>();
        services.AddScoped<IGradingScaleService, GradingScaleService>();
        services.AddScoped<GradebookReader>();
        services.AddScoped<StudentGradebook>();
        services.AddScoped<IGradebookService, GradebookService>();
        services.AddScoped<AppealRegrader>();
        services.AddScoped<AppealReader>();
        services.AddScoped<IAppealService, AppealService>();
        services.AddScoped<DocumentDataLoader>();
        services.AddScoped<IncidentDataLoader>();
        services.AddScoped<IDocumentService, DocumentService>();
    }

    private static void AddBankServices(this IServiceCollection services)
    {
        services.AddScoped<IBankAccessPolicy, BankAccessPolicy>();
        services.AddScoped<BankMapper>();
        services.AddScoped<BankSearch>();
        services.AddScoped<BankUsageReader>();
        services.AddScoped<DrawPoolResolver>();
        services.AddScoped<IBankCategoryService, BankCategoryService>();
        services.AddScoped<IBankQuestionService, BankQuestionService>();
        services.AddScoped<ITestBankService, TestBankService>();

        services.AddSingleton<IQuestionFormatConverter, ApecJsonConverter>();
        services.AddSingleton<IQuestionFormatConverter, MoodleXmlConverter>();
        services.AddSingleton<IQuestionFormatConverter, GiftConverter>();
        services.AddSingleton<IQuestionFormatConverter, AikenConverter>();
        services.AddSingleton<IQuestionFormatConverter, Qti21Converter>();
        services.AddScoped<ImportPreparer>();
        services.AddScoped<BankExportReader>();
        services.AddScoped<IQuestionInteropService, QuestionInteropService>();
    }

    private static void AddExamServices(this IServiceCollection services)
    {
        services.AddSingleton<OpaqueIds>();
        services.AddSingleton<AnswerTranslator>();
        services.AddSingleton<StudentQuestionPresenter>();
        services.AddSingleton<LogOnlyEventLimiter>();
        services.AddSingleton<AccessCodeThrottle>();
        services.AddSingleton<ServerSignals>();
        services.AddSingleton<ExamClock>();
        // Replaced by the API host (SignalR hub and its connection registry).
        services.TryAddSingleton<IExamNotifier, NullExamNotifier>();
        services.TryAddSingleton<IMonitorNotifier, NullMonitorNotifier>();
        services.TryAddSingleton<IHeartbeatTracker, NullHeartbeatTracker>();

        services.AddScoped<ExamPushes>();
        services.AddSingleton<QuestionExpiryTimers>();
        services.AddScoped<ExamUnitOfWork>();
        services.AddScoped<ExamSessionGate>();
        services.AddScoped<AttemptQuestionSource>();
        services.AddScoped<AttemptTimingService>();
        services.AddScoped<AttemptGrader>();
        services.AddScoped<AttemptFinalizer>();
        services.AddScoped<IViolationPolicy, ViolationPolicy>();
        services.AddScoped<AttemptStarter>();
        services.AddScoped<QuestionViewer>();
        services.AddScoped<AnswerRecorder>();
        services.AddScoped<ExamEvents>();
        services.AddScoped<IExamService, ExamService>();
        services.AddScoped<IStudentTestCatalog, StudentTestCatalog>();
        services.AddScoped<AttemptSweepWorker>();
        services.AddSingleton<IAttemptSweeper, AttemptSweeper>();
        services.AddHostedService<ExamSweepService>();
        services.AddSessionServices();
    }

    /// <summary>Classroom sessions, networks, accommodations, overrides and test kinds.</summary>
    private static void AddSessionServices(this IServiceCollection services)
    {
        services.TryAddSingleton<ILobbyNotifier, NullLobbyNotifier>();
        services.AddSingleton<SessionPins>();
        services.AddSingleton<PinThrottle>();
        services.AddScoped<NetworkGuard>();
        services.AddScoped<TermsResolver>();
        services.AddScoped<EligibilityChecker>();
        services.AddScoped<PracticeFeedback>();
        services.AddScoped<SessionViews>();
        services.AddScoped<SessionStarter>();
        services.AddScoped<IExamSessionService, ExamSessionService>();
        services.AddScoped<IStudentSessionService, StudentSessionService>();
        services.AddScoped<INetworkService, NetworkService>();
        services.AddScoped<IAccommodationService, AccommodationService>();
        services.AddScoped<ITestOverrideService, TestOverrideService>();
    }

    private static void AddResultsServices(this IServiceCollection services)
    {
        services.AddScoped<OwnedAttempts>();
        services.AddScoped<TestResultsReader>();
        services.AddScoped<AttemptReviewReader>();
        services.AddScoped<AttemptGradingCommands>();
        services.AddScoped<AttemptControlContext>();
        services.AddScoped<AttemptRestorer>();
        services.AddScoped<ITeacherResultsService, TeacherResultsService>();
        services.AddScoped<IAttemptControlService, AttemptControlService>();
        services.AddScoped<ILiveMonitorService, LiveMonitorService>();
        services.AddScoped<ITestStatisticsService, TestStatisticsService>();
        services.AddScoped<IResultExportService, ResultExportService>();
        services.AddScoped<ReviewWindow>();
        services.AddScoped<IStudentResultService, StudentResultService>();
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured (ConnectionStrings:{ConnectionStringName}).");
        }

        services.AddScoped<SystemSessionScope>();
        services.AddScoped<IDbSessionContextSource, CurrentUserSessionContextSource>();
        services.AddScoped<SessionContextConnectionInterceptor>();
        services.AddSingleton<AuditableEntityInterceptor>();

        services.AddDbContext<ApecShieldDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
                sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
            options.AddInterceptors(
                sp.GetRequiredService<SessionContextConnectionInterceptor>(),
                sp.GetRequiredService<AuditableEntityInterceptor>());
        });
    }
}
