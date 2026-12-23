using ModularBlazor.Module.ERP.FixedAssets.Core;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Classes;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Assets;

public static class AssetWords
{
    public static string Name(AssetStatus status) => status == AssetStatus.Disposed ? "disposed" : "active";

    public static AssetStatus? Status(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "" => null,
        "active" => AssetStatus.Active,
        "disposed" => AssetStatus.Disposed,
        _ => throw new DomainException("The status is active or disposed.")
    };
}

public sealed record AssetDto(
    string CompanyCode, string Number, string NameEn, string NameAr, string ClassCode, decimal Cost, decimal ResidualValue, DateOnly InServiceDate, string Method, int LifeMonths,
    decimal RatePercent, string? Location, string? Reference, string? Notes, string Status, int Version)
{
    public static AssetDto Of(Asset a) => new(a.CompanyCode, a.Number, a.NameEn, a.NameAr, a.ClassCode, a.Cost, a.ResidualValue, a.InServiceDate, MethodWords.Name(a.Method),
        a.LifeMonths, a.RatePercent, a.Location, a.Reference, a.Notes, AssetWords.Name(a.Status), a.Version);
}

public sealed record AssetPage(IReadOnlyList<AssetDto> Items, int Page, int PageSize, int Total);

/// <summary>
/// What the asset form holds. The method, life and rate are optional: left out, they come from the class (when a new asset is registered). A <c>Method</c> given
/// is the asset's own, whatever its class says.
/// </summary>
public sealed record AssetInput(
    string? NameEn, string? NameAr, string? ClassCode, decimal Cost, decimal ResidualValue, DateOnly? InServiceDate, string? Method, int? LifeMonths, decimal? RatePercent,
    string? Location, string? Reference, string? Notes);

internal static class AssetMapping
{
    /// <summary>The terms typed on the form, or the class's when none are typed.</summary>
    public static AssetDetails Details(AssetInput i, AssetClass cls)
    {
        if (i.InServiceDate is not { } date) throw new DomainException("The in-service date is needed.");
        var terms = string.IsNullOrWhiteSpace(i.Method)
            ? cls.Terms
            : new DepreciationTerms(MethodWords.Method(i.Method), i.LifeMonths ?? cls.LifeMonths, i.RatePercent ?? cls.RatePercent);
        if (string.IsNullOrWhiteSpace(i.Method) && (i.LifeMonths is not null || i.RatePercent is not null))
            terms = new(cls.Method, i.LifeMonths ?? cls.LifeMonths, i.RatePercent ?? cls.RatePercent);
        return new(i.NameEn, i.NameAr, cls.Code, i.Cost, i.ResidualValue, date, terms, i.Location, i.Reference, i.Notes);
    }
}

public sealed record ListAssetsQuery(string Company, string? Search, string? Status, int Page = 1, int PageSize = 20) : IQuery<Result<AssetPage>>;

public sealed class ListAssetsHandler(IReadRepository<Asset> assets, CompanyDirectory companies) : IQueryHandler<ListAssetsQuery, Result<AssetPage>>
{
    public const int MaxPageSize = 200;

    public async ValueTask<Result<AssetPage>> Handle(ListAssetsQuery query, CancellationToken ct)
    {
        if (query.Page is < 1 or > 1_000_000 || query.PageSize is < 1 or > MaxPageSize)
            return Result<AssetPage>.Invalid(new ValidationError("page", $"The page starts at 1 and holds 1 to {MaxPageSize} assets."));
        AssetStatus? status;
        try { status = AssetWords.Status(query.Status); }
        catch (DomainException e) { return Result<AssetPage>.Invalid(new ValidationError("status", e.Message)); }
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, AssetPage>();

        var items = await assets.ListAsync(new AssetsOfCompanySpec(company.Value.Code, query.Search, status, query.Page, query.PageSize), ct);
        return new AssetPage([.. items.Select(AssetDto.Of)], query.Page, query.PageSize, await assets.CountAsync(new AssetsOfCompanySpec(company.Value.Code, query.Search, status), ct));
    }
}

public sealed record GetAssetQuery(string Company, string Number) : IQuery<Result<AssetDto>>;

public sealed class GetAssetHandler(IReadRepository<Asset> assets) : IQueryHandler<GetAssetQuery, Result<AssetDto>>
{
    public async ValueTask<Result<AssetDto>> Handle(GetAssetQuery query, CancellationToken ct) =>
        await assets.FirstOrDefaultAsync(new AssetByNumberSpec(query.Company.Trim().ToUpperInvariant(), query.Number.Trim().ToUpperInvariant()), ct) is { } a
            ? AssetDto.Of(a)
            : Result<AssetDto>.NotFound($"There is no asset {query.Number} in {query.Company}.");
}

public sealed record CreateAssetCommand(string Company, string Number, AssetInput Input) : ICommand<Result<AssetDto>>;

public sealed class CreateAssetHandler(IRepository<Asset> assets, IReadRepository<AssetClass> classes, CompanyDirectory companies)
    : ICommandHandler<CreateAssetCommand, Result<AssetDto>>
{
    public async ValueTask<Result<AssetDto>> Handle(CreateAssetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, AssetDto>();
        var code = Rules.Code(command.Input.ClassCode);
        var cls = await classes.FirstOrDefaultAsync(new ClassByCodeSpec(company.Value.Code, code), ct);
        if (cls is null) return Result<AssetDto>.Invalid(new ValidationError("classCode", $"There is no asset class {code} in {company.Value.Code}."));
        if (!cls.IsActive) return Result<AssetDto>.Invalid(new ValidationError("classCode", $"The class {code} is not active."));

        var asset = Asset.Create(company.Value.Code, command.Number, AssetMapping.Details(command.Input, cls));
        if (await assets.FirstOrDefaultAsync(new AssetByNumberSpec(asset.CompanyCode, asset.Number), ct) is not null)
            return Result<AssetDto>.Conflict($"The asset {asset.Number} already exists in {asset.CompanyCode}.");
        await assets.AddAsync(asset, ct);
        return AssetDto.Of(asset);
    }
}

public sealed record UpdateAssetCommand(string Company, string Number, int Version, AssetInput Input) : ICommand<Result<AssetDto>>;

public sealed class UpdateAssetHandler(IRepository<Asset> assets, IReadRepository<AssetClass> classes) : ICommandHandler<UpdateAssetCommand, Result<AssetDto>>
{
    public async ValueTask<Result<AssetDto>> Handle(UpdateAssetCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var asset = await assets.FirstOrDefaultAsync(new AssetByNumberSpec(company, command.Number.Trim().ToUpperInvariant()), ct);
        if (asset is null) return Result<AssetDto>.NotFound($"There is no asset {command.Number} in {command.Company}.");
        if (asset.Version != command.Version) return Result<AssetDto>.Conflict(Stale.Message($"The asset {asset.Number}"));

        var code = Rules.Code(command.Input.ClassCode ?? asset.ClassCode);
        var cls = await classes.FirstOrDefaultAsync(new ClassByCodeSpec(company, code), ct);
        if (cls is null) return Result<AssetDto>.Invalid(new ValidationError("classCode", $"There is no asset class {code} in {company}."));
        if (!cls.IsActive && code != asset.ClassCode) return Result<AssetDto>.Invalid(new ValidationError("classCode", $"The class {code} is not active."));

        // A form that leaves the terms out keeps the asset's own, not the class's.
        var input = command.Input;
        if (string.IsNullOrWhiteSpace(input.Method) && input.LifeMonths is null && input.RatePercent is null && code == asset.ClassCode)
            input = input with { Method = MethodWords.Name(asset.Method), LifeMonths = asset.LifeMonths, RatePercent = asset.RatePercent };
        asset.Update(AssetMapping.Details(input, cls));
        await assets.UpdateAsync(asset, ct);
        return AssetDto.Of(asset);
    }
}
