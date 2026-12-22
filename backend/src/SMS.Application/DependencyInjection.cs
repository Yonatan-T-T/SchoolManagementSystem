using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Behaviors;

namespace SMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddValidatorsFromAssembly(assembly);

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            // Feature gate first: a request for a feature this school does not have is refused before validation.
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(InstitutionFeatureBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(SingleCurrencyBehavior<,>));
        });

        // University or K-12 (one per install). The "Institution" section is bound by the API; without it the default is University.
        services.AddOptions<SMS.Application.Common.Institution.InstitutionOptions>();
        services.AddSingleton<SMS.Application.Common.Institution.IInstitutionSettingsProvider, SMS.Application.Common.Institution.InstitutionSettingsProvider>();

        services.AddScoped<SMS.Application.Features.Notifications.INotifier, SMS.Application.Features.Notifications.Notifier>();

        return services;
    }
}
