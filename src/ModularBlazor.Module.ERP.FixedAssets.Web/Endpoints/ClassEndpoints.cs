using ModularBlazor.Module.ERP.FixedAssets.UseCases.Classes;

namespace ModularBlazor.Module.ERP.FixedAssets.Web.Endpoints;

/// <summary>A company's asset classes: the default depreciation terms new assets start from.</summary>
public static class ClassEndpoints
{
    public sealed record NewClass(string Code, ClassInput Input);
    public sealed record ClassEdit(int Version, ClassInput Input, bool IsActive);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(FixedAssetsPermissions.AssetsRead).WithName("FixedAssets_ListClasses");
        group.MapPost("/{company}", CreateAsync).RequirePermission(FixedAssetsPermissions.ClassesWrite).WithName("FixedAssets_CreateClass");
        group.MapPut("/{company}/{code}", UpdateAsync).RequirePermission(FixedAssetsPermissions.ClassesWrite).WithName("FixedAssets_UpdateClass");
    }

    private static async Task<Results<Ok<IReadOnlyList<ClassDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListClassesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<ClassDto>, ProblemHttpResult>> CreateAsync(string company, NewClass b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateClassCommand(company, b.Code, b.Input), ct)).ToCreatedResult(c => $"classes/{c.CompanyCode}/{c.Code}");

    private static async Task<Results<Ok<ClassDto>, ProblemHttpResult>> UpdateAsync(string company, string code, ClassEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateClassCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();
}
