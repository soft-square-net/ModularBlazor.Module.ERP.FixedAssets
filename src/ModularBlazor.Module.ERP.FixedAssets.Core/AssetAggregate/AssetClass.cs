namespace ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;

/// <summary>What is typed on the class form.</summary>
public sealed record AssetClassDetails(string? NameEn, string? NameAr, DepreciationMethod Method, int LifeMonths, decimal RatePercent);

/// <summary>
/// A kind of asset of a company (vehicles, computers, furniture) with the default depreciation terms a new asset of that class starts from. The accountant sets
/// the rates; none are built in. A class is deactivated, never deleted: assets keep their class code. Changing a class never changes an asset already registered.
/// </summary>
public sealed class AssetClass : AggregateRoot<int>, ITenantOwned
{
    private AssetClass() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public DepreciationMethod Method { get; private set; }
    public int LifeMonths { get; private set; }
    public decimal RatePercent { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public DepreciationTerms Terms => new(Method, LifeMonths, RatePercent);

    public static AssetClass Create(string companyCode, string code, AssetClassDetails details)
    {
        var item = new AssetClass { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), IsActive = true };
        item.Set(details);
        return item;
    }

    public void Update(AssetClassDetails details, bool isActive)
    {
        Set(details);
        IsActive = isActive;
        Version++;
    }

    private void Set(AssetClassDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        var terms = DepreciationTerms.Check(d.Method, d.LifeMonths, d.RatePercent);
        (NameEn, NameAr, Method, LifeMonths, RatePercent) = (en, ar, terms.Method, terms.LifeMonths, terms.RatePercent);
    }
}

public sealed class ClassesOfCompanySpec : Specification<AssetClass>
{
    public ClassesOfCompanySpec(string company) => Query.Where(c => c.CompanyCode == company).OrderBy(c => c.Code);
}

public sealed class ClassByCodeSpec : SingleResultSpecification<AssetClass>
{
    public ClassByCodeSpec(string company, string code) => Query.Where(c => c.CompanyCode == company && c.Code == code);
}
