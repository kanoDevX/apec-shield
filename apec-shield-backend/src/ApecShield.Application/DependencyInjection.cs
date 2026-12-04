using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Grading;
using ApecShield.Application.Features.Questions;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Application;

/// <summary>Registers application-layer services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<CollegeOptions>()
            .Bind(configuration.GetSection(CollegeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ExamOptions>()
            .Bind(configuration.GetSection(ExamOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<BootstrapOptions>()
            .Bind(configuration.GetSection(BootstrapOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IGradingService, GradingService>();
        services.AddSingleton<ICalculatedPreviewService, CalculatedPreviewService>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        return services;
    }
}
