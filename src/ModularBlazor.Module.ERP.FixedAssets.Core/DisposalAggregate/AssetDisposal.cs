using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;

public enum DisposalKind
{
    /// <summary>Sold for the proceeds.</summary>
    Sale = 1,

    /// <summary>Scrapped or written off: no proceeds.</summary>
    Scrap = 2
}

/// <summary>What disposing of an asset comes to, worked out before anything is saved (also for the preview on the screen).</summary>
/// <param name="Accumulated">All depreciation to the end of the disposal month, from the asset's terms.</param>
/// <param name="CatchUp">The part of it no approved run has covered yet: the months after the latest approved run, up to and including the disposal month.</param>
public sealed record DisposalFigures(decimal Cost, decimal Accumulated, decimal CatchUp, decimal BookValue, decimal Proceeds, decimal GainOrLoss);

/// <summary>
/// The book value at disposal and the gain or loss. Depreciation runs to the end of the disposal month (the asset is depreciated in the month it was put in service and in the
/// month it leaves). Runs cover the months up to the latest approved one; what is left is "catch-up" and is booked with the disposal. A company with no approved run yet
/// catches up only the disposal month, the same rule as a first run. Gain or loss = proceeds - book value.
/// </summary>
public static class Disposal
{
    public static DisposalFigures Figures(Asset asset, DateOnly date, decimal proceeds, (int Year, int Month)? lastApprovedRun)
    {
        if (asset.Status == AssetStatus.Disposed) throw new DomainException("The asset is already disposed.");
        if (date < asset.InServiceDate) throw new DomainException("The asset cannot be disposed of before it was put in service.");
        proceeds = Rules.Money(proceeds, "proceeds");
        var basis = lastApprovedRun ?? (date.AddMonths(-1).Year, date.AddMonths(-1).Month);
        if ((date.Year, date.Month).CompareTo(basis) < 0)
            throw new DomainException($"A depreciation run already covers {basis.Year}-{basis.Month:00}: the disposal cannot be dated before that month.");
        var accumulated = Depreciation.AccumulatedAt(asset, date.Year, date.Month);
        var covered = Depreciation.AccumulatedAt(asset, basis.Year, basis.Month);
        var catchUp = Math.Max(0m, accumulated - covered);
        var book = asset.Cost - accumulated;
        return new DisposalFigures(asset.Cost, accumulated, catchUp, book, proceeds, proceeds - book);
    }
}

/// <summary>
/// An asset sold or scrapped on a date, with the figures it was disposed at and where its entry in Finance stands. One per asset; kept for ever. The entry is asked of Finance
/// as a posting request and, if Finance refuses (a closed period, a missing rule), it is sent again once that is put right.
/// </summary>
public sealed class AssetDisposal : AggregateRoot<int>, ITenantOwned
{
    private AssetDisposal() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string AssetNumber { get; private set; } = "";
    public string ClassCode { get; private set; } = "";
    public DisposalKind Kind { get; private set; }
    public DateOnly Date { get; private set; }
    public string Currency { get; private set; } = "";
    public decimal Cost { get; private set; }
    public decimal Accumulated { get; private set; }
    public decimal CatchUp { get; private set; }
    public decimal Proceeds { get; private set; }
    public string? Note { get; private set; }
    public int Version { get; private set; }

    public LedgerStatus LedgerStatus { get; private set; }
    public int LedgerAttempt { get; private set; }
    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }

    public decimal BookValue => Cost - Accumulated;
    public decimal GainOrLoss => Proceeds - BookValue;

    public static AssetDisposal Create(Asset asset, DisposalKind kind, DateOnly date, DisposalFigures figures, string currency, string? note)
    {
        if (!Enum.IsDefined(kind)) throw new DomainException("A disposal is a sale or a scrapping.");
        if (kind == DisposalKind.Scrap && figures.Proceeds != 0) throw new DomainException("A scrapped asset has no proceeds; record a sale instead.");
        return new AssetDisposal
        {
            CompanyCode = asset.CompanyCode, AssetNumber = asset.Number, ClassCode = asset.ClassCode, Kind = kind, Date = date, Currency = currency,
            Cost = figures.Cost, Accumulated = figures.Accumulated, CatchUp = figures.CatchUp, Proceeds = figures.Proceeds, Note = Rules.Text(note, 500, "note")
        };
    }

    /// <summary>The entry is about to be (re)sent to Finance. Returns the attempt number to send.</summary>
    public int SendToLedger()
    {
        if (LedgerStatus == LedgerStatus.Posted) throw new DomainException("The disposal is already booked in Finance.");
        if (LedgerStatus == LedgerStatus.Pending) throw new DomainException("The disposal was sent to Finance and is waiting for its answer.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return LedgerAttempt;
    }

    public bool LedgerBooked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    public bool LedgerRefused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    private static string Limit(string text, int max) => text.Length <= max ? text : text[..max];
}

public sealed class DisposalOfAssetSpec : SingleResultSpecification<AssetDisposal>
{
    public DisposalOfAssetSpec(string company, string number) => Query.Where(d => d.CompanyCode == company && d.AssetNumber == number);
}

public sealed class DisposalsOfCompanySpec : Specification<AssetDisposal>
{
    public DisposalsOfCompanySpec(string company) => Query.Where(d => d.CompanyCode == company).OrderByDescending(d => d.Date).ThenBy(d => d.AssetNumber);
}

/// <summary>The latest run of the company that was approved (or posted): the months up to it are covered.</summary>
public sealed class LatestApprovedRunSpec : SingleResultSpecification<DepreciationRun>
{
    public LatestApprovedRunSpec(string company) =>
        Query.Where(r => r.CompanyCode == company && (r.Status == RunStatus.Approved || r.Status == RunStatus.Posted))
            .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Take(1);
}
