using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

public enum RunStatus
{
    /// <summary>Opened, nothing calculated.</summary>
    Draft,

    /// <summary>Amounts worked out; can be worked out again.</summary>
    Calculated,

    /// <summary>Checked and approved by a second person: locked.</summary>
    Approved,

    /// <summary>Finance wrote the entry: locked.</summary>
    Posted
}

/// <summary>Where the run's request to Finance stands. An approved run starts as None.</summary>
public enum LedgerStatus
{
    None,
    Pending,
    Posted,

    /// <summary>Finance refused (a closed period, a missing rule); the run can be sent again.</summary>
    Rejected
}

/// <summary>One asset's depreciation in a run. <c>AccumulatedAfter</c> is the asset's total depreciation at the end of that month.</summary>
public sealed class DepreciationLine
{
    private DepreciationLine() { } // EF Core

    internal DepreciationLine(string assetNumber, string classCode, decimal amount, decimal accumulatedAfter) =>
        (AssetNumber, ClassCode, Amount, AccumulatedAfter) = (assetNumber, classCode, amount, accumulatedAfter);

    public int Id { get; private set; }
    public string AssetNumber { get; private set; } = "";
    public string ClassCode { get; private set; } = "";
    public decimal Amount { get; private set; }
    public decimal AccumulatedAfter { get; private set; }
}

/// <summary>One class's total in a run.</summary>
public sealed record ClassTotal(string ClassCode, int Assets, decimal Amount);

/// <summary>
/// A company's depreciation for one month. Draft, Calculated (as often as needed), Approved by someone other than whoever calculated it, then Posted when Finance wrote the
/// entry. Approving locks it. Runs follow one another: after the first, a run is for the month after the latest one.
/// </summary>
public sealed class DepreciationRun : AggregateRoot<int>, ITenantOwned
{
    private readonly List<DepreciationLine> _lines = [];

    private DepreciationRun() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public RunStatus Status { get; private set; }
    public string Currency { get; private set; } = "";
    public DateTimeOffset? CalculatedAt { get; private set; }
    public string? CalculatedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public IReadOnlyList<DepreciationLine> Lines => _lines;
    public int Version { get; private set; }

    public LedgerStatus LedgerStatus { get; private set; }

    /// <summary>How many times the run was sent to Finance; it is the version of the request, so an answer to an older send is ignored.</summary>
    public int LedgerAttempt { get; private set; }

    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }

    public decimal Total => _lines.Sum(l => l.Amount);

    public IReadOnlyList<ClassTotal> ClassTotals => [.. _lines.GroupBy(l => l.ClassCode).OrderBy(g => g.Key).Select(g => new ClassTotal(g.Key, g.Count(), g.Sum(l => l.Amount)))];

    public static DepreciationRun Open(string companyCode, int year, int month, string currency)
    {
        if (year is < 2000 or > 2100) throw new DomainException("The year is between 2000 and 2100.");
        if (month is < 1 or > 12) throw new DomainException("The month is 1 to 12.");
        return new DepreciationRun { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Year = year, Month = month, Currency = currency };
    }

    /// <summary>The depreciation of every active asset for the run's month, worked out again each time. An asset that loses nothing this month has no line. Not after approval.</summary>
    public void Calculate(IEnumerable<Asset> assets, string? user, DateTimeOffset at)
    {
        if (Status is RunStatus.Approved or RunStatus.Posted) throw new DomainException("An approved run is locked and cannot be calculated again.");
        _lines.Clear();
        foreach (var asset in assets.Where(a => a.Status == AssetStatus.Active).OrderBy(a => a.Number))
        {
            var amount = Depreciation.ForMonth(asset, Year, Month);
            if (amount > 0) _lines.Add(new DepreciationLine(asset.Number, asset.ClassCode, amount, Depreciation.AccumulatedAt(asset, Year, Month)));
        }
        Status = RunStatus.Calculated;
        CalculatedAt = at;
        CalculatedBy = Rules.Text(user, 100, "user");
        Version++;
    }

    /// <summary>Approves a calculated run. The person who calculated it cannot approve it.</summary>
    public void Approve(string? user, DateTimeOffset at)
    {
        if (Status != RunStatus.Calculated) throw new DomainException(Status == RunStatus.Draft ? "Calculate the run first." : "The run is already approved.");
        if (_lines.Count == 0) throw new DomainException("There is nothing to approve: no asset loses value this month.");
        if (user is not null && user == CalculatedBy) throw new DomainException("The person who calculated the run cannot approve it.");
        Status = RunStatus.Approved;
        ApprovedAt = at;
        ApprovedBy = Rules.Text(user, 100, "user");
        Version++;
    }

    /// <summary>The run is about to be sent to Finance. Returns the attempt number to send.</summary>
    public int SendToLedger()
    {
        if (Status == RunStatus.Posted) throw new DomainException("The run is already posted to Finance.");
        if (Status != RunStatus.Approved) throw new DomainException("Only an approved run is sent to Finance.");
        if (LedgerStatus == LedgerStatus.Pending) throw new DomainException("The run was sent to Finance and is waiting for its answer.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return LedgerAttempt;
    }

    /// <summary>Finance's answer to send number <paramref name="attempt"/>. False: an answer to an older send, ignored.</summary>
    public bool LedgerBooked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || Status != RunStatus.Approved) return false;
        (Status, LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (RunStatus.Posted, LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    public bool LedgerRefused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || Status != RunStatus.Approved) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    private static string Limit(string text, int max) => text.Length <= max ? text : text[..max];

    public void EnsureCanBeDeleted()
    {
        if (Status is RunStatus.Approved or RunStatus.Posted) throw new DomainException("An approved run is kept.");
    }
}

public sealed class RunOfMonthSpec : SingleResultSpecification<DepreciationRun>
{
    public RunOfMonthSpec(string company, int year, int month, bool withLines = true)
    {
        Query.Where(r => r.CompanyCode == company && r.Year == year && r.Month == month);
        if (withLines) Query.Include(r => r.Lines);
    }
}

public sealed class RunsOfCompanySpec : Specification<DepreciationRun>
{
    public RunsOfCompanySpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.Year).ThenByDescending(r => r.Month);
}

/// <summary>A company's runs of one year with their lines, for the depreciation report.</summary>
public sealed class RunsWithLinesOfYearSpec : Specification<DepreciationRun>
{
    public RunsWithLinesOfYearSpec(string company, int year) => Query.Where(r => r.CompanyCode == company && r.Year == year).Include(r => r.Lines).AsNoTracking();
}

/// <summary>The runs Finance booked, oldest first, with their lines, a page at a time (for a replay).</summary>
public sealed class PostedRunsOfCompanySpec : Specification<DepreciationRun>
{
    public PostedRunsOfCompanySpec(string company, int skip, int take) =>
        Query.Where(r => r.CompanyCode == company && r.LedgerStatus == LedgerStatus.Posted).OrderBy(r => r.Year).ThenBy(r => r.Month).Include(r => r.Lines).Skip(skip).Take(take);
}

/// <summary>The company's latest run (by month), without its lines; the next run follows it.</summary>
public sealed class LatestRunSpec : SingleResultSpecification<DepreciationRun>
{
    public LatestRunSpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Take(1);
}
