using ModularBlazor.Module.ERP.FixedAssets.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>The owner dashboard of a company.</summary>
public static class DashboardEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(FixedAssetsPermissions.Read).WithName("FixedAssets_GetDashboard");
    }

    private static async Task<Results<Ok<DashboardDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDashboardQuery(company), ct)).ToOkResult();
}
