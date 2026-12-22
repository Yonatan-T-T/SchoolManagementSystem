using System.Collections.Concurrent;
using System.Reflection;
using MediatR;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;

namespace SMS.Application.Common.Behaviors;

/// <summary>
/// Refuses requests for features this kind of school does not have (see <see cref="RequiresFeatureAttribute"/>).
/// Runs first in the pipeline, so a K-12 user gets "not available" rather than a validation error.
/// Requests without the attribute pass straight through without reading the settings.
/// </summary>
public class InstitutionFeatureBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, RequiresFeatureAttribute?> Attributes = new();
    private readonly IInstitutionSettingsProvider _settings;

    public InstitutionFeatureBehavior(IInstitutionSettingsProvider settings) => _settings = settings;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var required = Attributes.GetOrAdd(request.GetType(), t => t.GetCustomAttribute<RequiresFeatureAttribute>(inherit: true));
        if (required is not null)
        {
            var settings = await _settings.GetAsync(cancellationToken);
            if (!settings.IsEnabled(required.Feature))
                throw new FeatureUnavailableException(required.Feature);
        }

        return await next();
    }
}
