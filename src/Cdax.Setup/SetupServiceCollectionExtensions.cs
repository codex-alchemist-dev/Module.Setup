using Microsoft.Extensions.DependencyInjection;

namespace Cdax.Setup;

/// <summary>
/// The <c>IServiceCollection</c> adapter (doc 85 P-04). The core works without a container: every type takes its naming as a
/// parameter, and this method only makes the host's naming available to a container.
/// </summary>
public static class SetupServiceCollectionExtensions
{
    /// <summary>
    /// Registers the host's <see cref="SetupNamingOptions"/> as a singleton, so services that resolve it get the same values as
    /// the static calls the host makes. Pass the naming once, at the composition root.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="naming">The host's naming. Null registers <see cref="SetupNamingOptions.Default"/>.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddCdaxSetup(this IServiceCollection services, SetupNamingOptions? naming = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(naming ?? SetupNamingOptions.Default);
        return services;
    }
}
