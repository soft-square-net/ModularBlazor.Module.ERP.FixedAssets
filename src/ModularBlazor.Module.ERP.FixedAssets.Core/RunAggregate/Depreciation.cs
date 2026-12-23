using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

/// <summary>
/// What an asset has lost by the end of its n-th month in service, worked out from its terms alone (no history), so the amount of any month is the difference of two
/// such totals and the sum over the asset's life is exactly cost minus residual value. Month 1 is the month it was put in service.
/// </summary>
public static class Depreciation
{
    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>The month number of (year, month) for an asset put in service on <paramref name="inService"/>: 1 in that month, 0 or less before it.</summary>
    public static int MonthNumber(DateOnly inService, int year, int month) => (year - inService.Year) * 12 + month - inService.Month + 1;

    /// <summary>Total depreciation after <paramref name="months"/> months: straight line spreads cost less residual evenly; declining balance takes the yearly rate / 12 of the book value
    /// each month, never below the residual value; at the end of the life either is down to the residual value.</summary>
    public static decimal Accumulated(decimal cost, decimal residual, DepreciationTerms terms, int months)
    {
        var depreciable = cost - residual;
        if (months <= 0 || depreciable <= 0) return 0m;
        if (months >= terms.LifeMonths) return depreciable;
        if (terms.Method == DepreciationMethod.StraightLine) return Round(depreciable * months / terms.LifeMonths);
        var factor = (decimal)Math.Pow(1d - (double)terms.RatePercent / 100d / 12d, months);
        var bookValue = Math.Max(residual, Round(cost * factor));
        return Math.Min(depreciable, cost - bookValue);
    }

    /// <summary>What the asset loses in one calendar month (0 before it is in service and after its life).</summary>
    public static decimal ForMonth(Asset asset, int year, int month)
    {
        var n = MonthNumber(asset.InServiceDate, year, month);
        if (n < 1) return 0m;
        return Accumulated(asset.Cost, asset.ResidualValue, asset.Terms, n) - Accumulated(asset.Cost, asset.ResidualValue, asset.Terms, n - 1);
    }

    public static decimal AccumulatedAt(Asset asset, int year, int month) =>
        Accumulated(asset.Cost, asset.ResidualValue, asset.Terms, MonthNumber(asset.InServiceDate, year, month));
}
