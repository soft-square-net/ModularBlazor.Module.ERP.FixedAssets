using ModularBlazor.Module.ERP.FixedAssets.UseCases.Reports;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>The asset register with book values, and depreciation by class and month; each also as an Excel file.</summary>
public static class ReportEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/register", RegisterAsync).RequirePermission(FixedAssetsPermissions.AssetsRead).WithName("FixedAssets_GetRegister");
        group.MapGet("/{company}/register/export", ExportRegisterAsync).RequirePermission(FixedAssetsPermissions.Export).WithName("FixedAssets_ExportRegister");
        group.MapGet("/{company}/depreciation", DepreciationAsync).RequirePermission(FixedAssetsPermissions.RunRead).WithName("FixedAssets_GetDepreciation");
        group.MapGet("/{company}/depreciation/export", ExportDepreciationAsync).RequirePermission(FixedAssetsPermissions.Export).WithName("FixedAssets_ExportDepreciation");
    }

    private static async Task<Results<Ok<RegisterDto>, ProblemHttpResult>> RegisterAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetRegisterQuery(company, year, month), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportRegisterAsync(string company, int year, int month, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportRegisterQuery(company, year, month, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<DepreciationReportDto>, ProblemHttpResult>> DepreciationAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDepreciationQuery(company, year), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportDepreciationAsync(string company, int year, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportDepreciationQuery(company, year, arabic), ct)).ToOkResult();
}
