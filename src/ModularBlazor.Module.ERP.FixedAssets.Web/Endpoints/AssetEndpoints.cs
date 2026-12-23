using ModularBlazor.Module.ERP.FixedAssets.UseCases.Assets;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>The asset register of a company.</summary>
public static class AssetEndpoints
{
    public sealed record NewAsset(string Number, AssetInput Input);
    public sealed record AssetEdit(int Version, AssetInput Input);

    /// <param name="Content">The .xlsx or .csv file.</param>
    public sealed record ImportRequest(byte[] Content, bool Preview);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(FixedAssetsPermissions.AssetsRead).WithName("FixedAssets_ListAssets");
        group.MapGet("/{company}/{number}", GetAsync).RequirePermission(FixedAssetsPermissions.AssetsRead).WithName("FixedAssets_GetAsset");
        group.MapPost("/{company}", CreateAsync).RequirePermission(FixedAssetsPermissions.AssetsWrite).WithName("FixedAssets_CreateAsset");
        group.MapPut("/{company}/{number}", UpdateAsync).RequirePermission(FixedAssetsPermissions.AssetsWrite).WithName("FixedAssets_UpdateAsset");
        group.MapPost("/{company}/import", ImportAsync).RequirePermission(FixedAssetsPermissions.AssetsWrite).WithName("FixedAssets_ImportAssets");
    }

    private static async Task<Results<Ok<AssetPage>, ProblemHttpResult>> ListAsync(string company, string? search, string? status, ISender sender, CancellationToken ct, int page = 1, int pageSize = 20) =>
        (await sender.Send(new ListAssetsQuery(company, search, status, page, pageSize), ct)).ToOkResult();

    private static async Task<Results<Ok<AssetDto>, ProblemHttpResult>> GetAsync(string company, string number, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetAssetQuery(company, number), ct)).ToOkResult();

    private static async Task<Results<Created<AssetDto>, ProblemHttpResult>> CreateAsync(string company, NewAsset b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateAssetCommand(company, b.Number, b.Input), ct)).ToCreatedResult(a => $"assets/{a.CompanyCode}/{a.Number}");

    private static async Task<Results<Ok<AssetDto>, ProblemHttpResult>> UpdateAsync(string company, string number, AssetEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateAssetCommand(company, number, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<ImportResult>, ProblemHttpResult>> ImportAsync(string company, ImportRequest b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ImportAssetsCommand(company, b.Content, b.Preview), ct)).ToOkResult();
}
