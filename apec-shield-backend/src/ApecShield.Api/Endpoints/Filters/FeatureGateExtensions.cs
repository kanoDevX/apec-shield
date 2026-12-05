namespace ApecShield.Api.Endpoints.Filters;

internal static class FeatureGateExtensions
{
    /// <summary>Adds <see cref="FeatureGateFilter"/> for <paramref name="feature"/>; a feature that is off gives 403 FEATURE_DISABLED.</summary>
    public static TBuilder RequireFeature<TBuilder>(this TBuilder builder, string feature)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter(new FeatureGateFilter(feature));
        builder.WithMetadata(new RequiredFeature(feature));
        return builder;
    }
}
