using ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>A company's monthly depreciation runs.</summary>
public static class RunEndpoints
{
    public sealed record VersionBody(int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(FixedAssetsPermissions.RunRead).WithName("FixedAssets_ListRuns");
        group.MapGet("/{company}/{year:int}/{month:int}", GetAsync).RequirePermission(FixedAssetsPermissions.RunRead).WithName("FixedAssets_GetRun");
        group.MapPost("/{company}/{year:int}/{month:int}", OpenAsync).RequirePermission(FixedAssetsPermissions.RunCalculate).WithName("FixedAssets_OpenRun");
        group.MapPost("/{company}/{year:int}/{month:int}/calculate", CalculateAsync).RequirePermission(FixedAssetsPermissions.RunCalculate).WithName("FixedAssets_CalculateRun");
        group.MapPost("/{company}/{year:int}/{month:int}/approve", ApproveAsync).RequirePermission(FixedAssetsPermissions.RunApprove).WithName("FixedAssets_ApproveRun");
        group.MapPost("/{company}/{year:int}/{month:int}/post", PostAsync).RequirePermission(FixedAssetsPermissions.RunPost).WithName("FixedAssets_PostRun");
        group.MapDelete("/{company}/{year:int}/{month:int}", DeleteAsync).RequirePermission(FixedAssetsPermissions.RunCalculate).WithName("FixedAssets_DeleteRun");
    }

    private static async Task<Results<Ok<IReadOnlyList<RunDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListRunsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> GetAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetRunQuery(company, year, month), ct)).ToOkResult();

    private static async Task<Results<Created<RunDto>, ProblemHttpResult>> OpenAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new OpenRunCommand(company, year, month), ct)).ToCreatedResult(r => $"runs/{r.CompanyCode}/{r.Year}/{r.Month}");

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> CalculateAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CalculateRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> ApproveAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ApproveRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> PostAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PostRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteRunCommand(company, year, month), ct)).ToNoContentResult();
}
