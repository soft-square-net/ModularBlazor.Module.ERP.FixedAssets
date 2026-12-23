using Carter;
using ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

namespace ModularBlazor.Module.ERP.FixedAssets.Web;

public sealed class FixedAssetsRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own groups (module code, unloads with it). One tag keeps one typed client (FixedAssetsClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        ClassEndpoints.Map(app.MapGroup("/classes").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        RunEndpoints.Map(app.MapGroup("/runs").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        DisposalEndpoints.Map(app.MapGroup("/disposals").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        ReportEndpoints.Map(app.MapGroup("/reports").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
        AssetEndpoints.Map(app.MapGroup("/assets").WithTags("FixedAssets").AddEndpointFilter<FixedAssetsProblemsFilter>());
    }
}
