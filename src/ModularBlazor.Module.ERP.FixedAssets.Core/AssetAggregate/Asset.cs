namespace ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;

public enum AssetStatus
{
    Active = 1,

    /// <summary>Sold or scrapped (slice FA3); it keeps its history and no longer depreciates.</summary>
    Disposed = 2
}

/// <summary>What is typed on the asset form. The terms are the asset's own, copied from its class when it was registered.</summary>
public sealed record AssetDetails(
    string? NameEn, string? NameAr, string ClassCode, decimal Cost, decimal ResidualValue, DateOnly InServiceDate, DepreciationTerms Terms,
    string? Location, string? Reference, string? Notes);

/// <summary>
/// A fixed asset of a company: what it cost, when it was put in service, what it is worth at the end (residual value), and the terms it depreciates by. Its purchase
/// is booked by Finance's bill as usual; the register only records it (<see cref="Reference"/> names the bill). An asset keeps its own terms, so a later change of
/// its class does not rewrite it.
/// </summary>
public sealed class Asset : AggregateRoot<int>, ITenantOwned
{
    public const int MinYear = 1990, MaxYear = 2100;

    private Asset() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string ClassCode { get; private set; } = "";
    public decimal Cost { get; private set; }
    public decimal ResidualValue { get; private set; }
    public DateOnly InServiceDate { get; private set; }
    public DepreciationMethod Method { get; private set; }
    public int LifeMonths { get; private set; }
    public decimal RatePercent { get; private set; }
    public string? Location { get; private set; }
    public string? Reference { get; private set; }
    public string? Notes { get; private set; }
    public AssetStatus Status { get; private set; }
    public int Version { get; private set; }

    public DepreciationTerms Terms => new(Method, LifeMonths, RatePercent);

    public static Asset Create(string companyCode, string number, AssetDetails details)
    {
        var asset = new Asset { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Number = Rules.Code(number), Status = AssetStatus.Active };
        asset.Set(details);
        return asset;
    }

    public void Update(AssetDetails details)
    {
        if (Status == AssetStatus.Disposed) throw new DomainException("A disposed asset cannot be changed.");
        Set(details);
        Version++;
    }

    /// <summary>The asset is sold or scrapped: it keeps its history and is no longer depreciated or changed.</summary>
    public void Dispose()
    {
        if (Status == AssetStatus.Disposed) throw new DomainException("The asset is already disposed.");
        Status = AssetStatus.Disposed;
        Version++;
    }

    private void Set(AssetDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        var cost = Rules.Money(d.Cost, "cost");
        if (cost <= 0) throw new DomainException("The cost is more than zero.");
        var residual = Rules.Money(d.ResidualValue, "residual value");
        if (residual > cost) throw new DomainException("The residual value cannot be more than the cost.");
        if (d.InServiceDate.Year is < MinYear or > MaxYear) throw new DomainException($"The in-service date is in {MinYear} to {MaxYear}.");
        var terms = DepreciationTerms.Check(d.Terms.Method, d.Terms.LifeMonths, d.Terms.RatePercent);
        (NameEn, NameAr, ClassCode, Cost, ResidualValue, InServiceDate) = (en, ar, Rules.Code(d.ClassCode), cost, residual, d.InServiceDate);
        (Method, LifeMonths, RatePercent) = (terms.Method, terms.LifeMonths, terms.RatePercent);
        (Location, Reference, Notes) = (Rules.Text(d.Location, 200, "location"), Rules.Text(d.Reference, 100, "reference"), Rules.Text(d.Notes, 500, "note"));
    }
}

public sealed class AssetByNumberSpec : SingleResultSpecification<Asset>
{
    public AssetByNumberSpec(string company, string number) => Query.Where(a => a.CompanyCode == company && a.Number == number);
}

/// <summary>A company's assets, filtered by text (number or either name) and status, by number. Also counted without the page.</summary>
public sealed class AssetsOfCompanySpec : Specification<Asset>
{
    public AssetsOfCompanySpec(string company, string? search, AssetStatus? status, int? page = null, int? pageSize = null)
    {
        Query.Where(a => a.CompanyCode == company);
        if (status is { } s) Query.Where(a => a.Status == s);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToUpperInvariant();
            Query.Where(a => a.Number.Contains(text) || a.NameEn.ToUpper().Contains(text) || a.NameAr.Contains(search.Trim()));
        }
        Query.OrderBy(a => a.Number);
        if (page is { } p && pageSize is { } n) Query.Skip((p - 1) * n).Take(n);
    }
}
