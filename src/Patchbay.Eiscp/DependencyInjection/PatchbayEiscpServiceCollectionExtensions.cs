using Microsoft.Extensions.DependencyInjection;
using Patchbay.Eiscp.Connection;

namespace Microsoft.Extensions.DependencyInjection;

public static class PatchbayEiscpServiceCollectionExtensions
{
    public static IServiceCollection AddPatchbayEiscp(this IServiceCollection services)
    {
        services.AddSingleton<IEiscpClientFactory>(sp =>
        {
            var system = sp.GetRequiredService<Akka.Actor.ActorSystem>();
            return new EiscpClientFactory(system);
        });

        return services;
    }
}
