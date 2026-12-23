using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.FixedAssets.Web.Configurations;

namespace ModularBlazor.Module.ERP.FixedAssets.Web;

public sealed class FixedAssetsModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-fixedassets", "FixedAssets", "0.5.0", "erp-fixedassets")
    {
        Description = "ERP fixed assets: the asset register and monthly depreciation, booked through Finance. This slice (FA0) has the module, its company copy and an empty page.",
        DefaultSettings = new Dictionary<string, string?> { ["FixedAssets:ApiBaseUrl"] = "" },
        Permissions = FixedAssetsPermissions.All,
        Subscriptions = FixedAssetsEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
