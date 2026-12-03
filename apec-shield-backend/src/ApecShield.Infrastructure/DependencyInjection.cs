using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Interceptors;
using ApecShield.Infrastructure.Persistence.Security;
using ApecShield.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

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

        services.AddPersistence(configuration);
        services.AddIdentityStore();

        return services;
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

    private static void AddIdentityStore(this IServiceCollection services)
    {
        // Sign-in, tokens and lockout policy are configured in backend prompt 03.
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars = 6;
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<ApecShieldDbContext>();
    }
}
