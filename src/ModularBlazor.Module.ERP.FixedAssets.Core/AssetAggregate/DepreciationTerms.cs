namespace ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;

public enum DepreciationMethod
{
    /// <summary>The same amount every month: (cost - residual value) / life in months.</summary>
    StraightLine = 1,

    /// <summary>A yearly percentage of the book value, taken monthly; never below the residual value.</summary>
    DecliningBalance = 2
}

/// <summary>How an asset loses value: the method, the life in months, and for declining balance the yearly rate.</summary>
public sealed record DepreciationTerms(DepreciationMethod Method, int LifeMonths, decimal RatePercent)
{
    /// <summary>Checks the terms and returns them in their final form (a straight-line asset has no rate).</summary>
    public static DepreciationTerms Check(DepreciationMethod method, int lifeMonths, decimal ratePercent)
    {
        if (!Enum.IsDefined(method)) throw new DomainException("The method is straight line or declining balance.");
        if (lifeMonths is < 1 or > Rules.MaxLifeMonths) throw new DomainException($"The life is 1 to {Rules.MaxLifeMonths} months.");
        if (method == DepreciationMethod.StraightLine) return new(method, lifeMonths, 0m);
        if (ratePercent is <= 0 or > 100 || ratePercent != decimal.Round(ratePercent, 2))
            throw new DomainException("The yearly rate of declining balance is a percentage above 0 and up to 100, with at most two decimals.");
        return new(method, lifeMonths, ratePercent);
    }
}
