using System.Security.Cryptography;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Persistence.Seeding;

/// <summary>
/// Creates demo accounts for local development. Each password is random and is written once to the
/// console (never to the log files). Runs only in Development when <c>Seed:DemoData=true</c>, and only
/// when no demo teacher exists yet.
/// </summary>
public static partial class DevelopmentDataSeeder
{
    private const string CharacterPool = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%*?";

    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var environment = services.GetRequiredService<IHostEnvironment>();
        if (!environment.IsDevelopment())
        {
            return;
        }

        var options = services.GetRequiredService<IOptions<SeedOptions>>().Value;
        if (!options.MigrateOnStartup && !options.DemoData)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DevelopmentDataSeeder));

        if (options.MigrateOnStartup || options.DemoData)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        if (options.DemoData)
        {
            await SeedDemoDataAsync(scope.ServiceProvider, db, logger, cancellationToken);
        }
    }

    private static async Task SeedDemoDataAsync(IServiceProvider services, ApecShieldDbContext db, ILogger logger,
        CancellationToken cancellationToken)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var time = services.GetRequiredService<TimeProvider>();
        if (await users.FindByNameAsync("demo.teacher1") is not null)
        {
            LogAlreadySeeded(logger);
            return;
        }

        var credentials = new List<(string Login, string Password)>();
        var teachers = new List<AppUser>();
        for (var i = 1; i <= 2; i++)
        {
            teachers.Add(await CreateUserAsync(users, $"demo.teacher{i}", $"Demo Teacher {i}", Roles.Teacher, credentials));
        }

        var group = StudentGroup.Create("DEMO-25-1", 2025);
        var students = new List<AppUser>();
        for (var i = 1; i <= 5; i++)
        {
            var student = await CreateUserAsync(users, $"demo.student{i}", $"Demo Student {i}", Roles.Student, credentials);
            students.Add(student);
        }

        db.StudentGroups.Add(group);
        foreach (var student in students)
        {
            group.AddMember(student.Id);
        }

        var module = Module.Create(teachers[0].Id, "Reservoir Engineering (demo)", "RE-101", "Demo module for local development.", AcademicDefaults.SemesterId);
        db.Modules.Add(module);
        foreach (var student in students)
        {
            module.AssignStudent(student.Id, teachers[0].Id, time.GetUtcNow(), group.Id);
        }

        await db.SaveChangesAsync(cancellationToken);

        // Console on purpose: credentials must never reach structured logs or log shipping.
        await Console.Out.WriteLineAsync("=== APEC Shield demo accounts (shown once, development only) ===");
        foreach (var (login, password) in credentials)
        {
            await Console.Out.WriteLineAsync($"  {login,-16} {password}");
        }

        await Console.Out.WriteLineAsync("================================================================");
        LogSeeded(logger, credentials.Count);
    }

    private static async Task<AppUser> CreateUserAsync(UserManager<AppUser> users, string login, string fullName,
        string role, List<(string Login, string Password)> credentials)
    {
        var user = new AppUser { UserName = login, FullName = fullName, MustChangePassword = true };
        var password = RandomPassword(16);
        EnsureSucceeded(await users.CreateAsync(user, password));
        EnsureSucceeded(await users.AddToRoleAsync(user, role));
        credentials.Add((login, password));
        return user;
    }

    private static string RandomPassword(int length)
    {
        // Guarantees every character class required by the password policy, then fills randomly.
        var chars = new List<char>
        {
            "ABCDEFGHJKLMNPQRSTUVWXYZ"[RandomNumberGenerator.GetInt32(24)],
            "abcdefghijkmnopqrstuvwxyz"[RandomNumberGenerator.GetInt32(25)],
            "23456789"[RandomNumberGenerator.GetInt32(8)],
            "!@#$%*?"[RandomNumberGenerator.GetInt32(7)],
        };
        while (chars.Count < length)
        {
            chars.Add(CharacterPool[RandomNumberGenerator.GetInt32(CharacterPool.Length)]);
        }

        var array = chars.ToArray();
        RandomNumberGenerator.Shuffle(array.AsSpan());
        return new string(array);
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Demo seeding failed: " + string.Join("; ", result.Errors.Select(e => e.Code)));
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data already present; seeding skipped")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Seeded {Count} demo accounts (development only)")]
    private static partial void LogSeeded(ILogger logger, int count);
}
