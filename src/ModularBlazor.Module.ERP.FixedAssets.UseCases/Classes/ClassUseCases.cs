using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Classes;

/// <summary>The words the API uses for a depreciation method.</summary>
public static class MethodWords
{
    public const string StraightLine = "straight-line", DecliningBalance = "declining-balance";

    public static string Name(DepreciationMethod method) => method == DepreciationMethod.DecliningBalance ? DecliningBalance : StraightLine;

    public static DepreciationMethod Method(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        StraightLine => DepreciationMethod.StraightLine,
        DecliningBalance => DepreciationMethod.DecliningBalance,
        _ => throw new DomainException("The method is straight-line or declining-balance.")
    };
}

public sealed record ClassDto(string CompanyCode, string Code, string NameEn, string NameAr, string Method, int LifeMonths, decimal RatePercent, bool IsActive, int Version)
{
    public static ClassDto Of(AssetClass c) => new(c.CompanyCode, c.Code, c.NameEn, c.NameAr, MethodWords.Name(c.Method), c.LifeMonths, c.RatePercent, c.IsActive, c.Version);
}

/// <param name="Method">"straight-line" or "declining-balance".</param>
/// <param name="RatePercent">The yearly rate of declining balance; ignored for straight line.</param>
public sealed record ClassInput(string? NameEn, string? NameAr, string? Method, int LifeMonths, decimal RatePercent)
{
    internal AssetClassDetails ToDetails() => new(NameEn, NameAr, MethodWords.Method(Method), LifeMonths, RatePercent);
}

public sealed record ListClassesQuery(string Company) : IQuery<Result<IReadOnlyList<ClassDto>>>;

public sealed class ListClassesHandler(IReadRepository<AssetClass> classes, CompanyDirectory companies) : IQueryHandler<ListClassesQuery, Result<IReadOnlyList<ClassDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ClassDto>>> Handle(ListClassesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<ClassDto>>();
        return Result<IReadOnlyList<ClassDto>>.Success([.. (await classes.ListAsync(new ClassesOfCompanySpec(company.Value.Code), ct)).Select(ClassDto.Of)]);
    }
}

public sealed record CreateClassCommand(string Company, string Code, ClassInput Input) : ICommand<Result<ClassDto>>;

public sealed class CreateClassHandler(IRepository<AssetClass> classes, CompanyDirectory companies) : ICommandHandler<CreateClassCommand, Result<ClassDto>>
{
    public async ValueTask<Result<ClassDto>> Handle(CreateClassCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ClassDto>();
        var item = AssetClass.Create(company.Value.Code, command.Code, command.Input.ToDetails());
        if (await classes.FirstOrDefaultAsync(new ClassByCodeSpec(item.CompanyCode, item.Code), ct) is not null)
            return Result<ClassDto>.Conflict($"The class {item.Code} already exists in {item.CompanyCode}.");
        await classes.AddAsync(item, ct);
        return ClassDto.Of(item);
    }
}

public sealed record UpdateClassCommand(string Company, string Code, int Version, ClassInput Input, bool IsActive) : ICommand<Result<ClassDto>>;

/// <summary>Changes a class. Assets already registered keep the terms they were registered with.</summary>
public sealed class UpdateClassHandler(IRepository<AssetClass> classes) : ICommandHandler<UpdateClassCommand, Result<ClassDto>>
{
    public async ValueTask<Result<ClassDto>> Handle(UpdateClassCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var code = command.Code.Trim().ToUpperInvariant();
        var item = await classes.FirstOrDefaultAsync(new ClassByCodeSpec(company, code), ct);
        if (item is null) return Result<ClassDto>.NotFound($"There is no class {command.Code} in {command.Company}.");
        if (item.Version != command.Version) return Result<ClassDto>.Conflict(Stale.Message($"The class {code}"));
        item.Update(command.Input.ToDetails(), command.IsActive);
        await classes.UpdateAsync(item, ct);
        return ClassDto.Of(item);
    }
}
