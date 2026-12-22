using SMS.Application.Common.Institution;

namespace SMS.Application.Common.Exceptions;

/// <summary>The request belongs to a feature this kind of school does not have (for example course registration in a K-12 school).</summary>
public class FeatureUnavailableException : Exception
{
    public FeatureUnavailableException(InstitutionFeature feature)
        : base("This feature is not available in this school's setup.")
    {
        Feature = feature;
    }

    public InstitutionFeature Feature { get; }
}
