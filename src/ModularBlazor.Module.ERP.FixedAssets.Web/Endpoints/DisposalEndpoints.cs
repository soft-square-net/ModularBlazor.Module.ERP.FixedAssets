using ModularBlazor.Module.ERP.FixedAssets.UseCases.Disposals;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>Selling or scrapping assets.</summary>
public static class DisposalEndpoints
{
    /// <param name="Version">The asset's version, as the register showed it.</param>
    public sealed record DisposeBody(int Version, DisposalInput Input);

    public sealed record VersionBody(int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(FixedAssetsPermissions.DisposalsRead).WithName("FixedAssets_ListDisposals");
        group.MapGet("/{company}/{number}", GetAsync).RequirePermission(FixedAssetsPermissions.DisposalsRead).WithName("FixedAssets_GetDisposal");
        group.MapGet("/{company}/{number}/preview", PreviewAsync).RequirePermission(FixedAssetsPermissions.DisposalsRead).WithName("FixedAssets_PreviewDisposal");
        group.MapPost("/{company}/{number}", DisposeAsync).RequirePermission(FixedAssetsPermissions.DisposalsWrite).WithName("FixedAssets_DisposeAsset");
        group.MapPost("/{company}/{number}/post", PostAsync).RequirePermission(FixedAssetsPermissions.DisposalsWrite).WithName("FixedAssets_PostDisposal");
    }

    private static async Task<Results<Ok<IReadOnlyList<DisposalDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListDisposalsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<DisposalDto>, ProblemHttpResult>> GetAsync(string company, string number, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDisposalQuery(company, number), ct)).ToOkResult();

    private static async Task<Results<Ok<FiguresDto>, ProblemHttpResult>> PreviewAsync(string company, string number, DateOnly date, decimal proceeds, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PreviewDisposalQuery(company, number, date, proceeds), ct)).ToOkResult();

    private static async Task<Results<Created<DisposalDto>, ProblemHttpResult>> DisposeAsync(string company, string number, DisposeBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DisposeAssetCommand(company, number, b.Version, b.Input), ct)).ToCreatedResult(d => $"disposals/{d.CompanyCode}/{d.AssetNumber}");

    private static async Task<Results<Ok<DisposalDto>, ProblemHttpResult>> PostAsync(string company, string number, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PostDisposalCommand(company, number, b.Version), ct)).ToOkResult();
}
