using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Infrastructure;
using ModularBlazor.Module.ERP.FixedAssets.UseCases;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<FixedAssetsOptions>(settings.GetSection("FixedAssets"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(FixedAssetsEvents.CompanyChanged);

        services.AddMediatorSourceGen();
        return services;
    }
}
