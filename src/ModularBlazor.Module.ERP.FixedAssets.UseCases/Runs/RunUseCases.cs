using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

public sealed record RunLineDto(string AssetNumber, string ClassCode, decimal Amount, decimal AccumulatedAfter);

public sealed record ClassTotalDto(string ClassCode, int Assets, decimal Amount);

/// <summary>A run with its totals per class. <c>Lines</c> (one per asset) is empty in the list of runs.</summary>
public sealed record RunDto(
    string CompanyCode, int Year, int Month, string Status, string Currency, DateTimeOffset? CalculatedAt, string? CalculatedBy, DateTimeOffset? ApprovedAt, string? ApprovedBy,
    int AssetCount, decimal Total, IReadOnlyList<ClassTotalDto> Classes, IReadOnlyList<RunLineDto> Lines, int Version,
    string LedgerStatus = "none", string? LedgerEntry = null, string? LedgerCode = null, string? LedgerReason = null)
{
    public static RunDto Of(DepreciationRun r, bool withLines) => new(r.CompanyCode, r.Year, r.Month, r.Status.ToString().ToLowerInvariant(), r.Currency, r.CalculatedAt, r.CalculatedBy,
        r.ApprovedAt, r.ApprovedBy, r.Lines.Count, r.Total, [.. r.ClassTotals.Select(c => new ClassTotalDto(c.ClassCode, c.Assets, c.Amount))],
        withLines ? [.. r.Lines.OrderBy(l => l.AssetNumber).Select(l => new RunLineDto(l.AssetNumber, l.ClassCode, l.Amount, l.AccumulatedAfter))] : [], r.Version,
        r.LedgerStatus.ToString().ToLowerInvariant(), r.LedgerEntry, r.LedgerCode, r.LedgerReason);
}

internal static class RunKeys
{
    public static ValidationError? Check(int year, int month) =>
        year is < 2000 or > 2100 ? new ValidationError("year", "The year is between 2000 and 2100.")
        : month is < 1 or > 12 ? new ValidationError("month", "The month is 1 to 12.") : null;
}

public sealed record ListRunsQuery(string Company) : IQuery<Result<IReadOnlyList<RunDto>>>;

public sealed class ListRunsHandler(IReadRepository<DepreciationRun> runs, CompanyDirectory companies) : IQueryHandler<ListRunsQuery, Result<IReadOnlyList<RunDto>>>
{
    public async ValueTask<Result<IReadOnlyList<RunDto>>> Handle(ListRunsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<RunDto>>();
        var all = await runs.ListAsync(new RunsOfCompanySpec(company.Value.Code), ct);
        return Result<IReadOnlyList<RunDto>>.Success([.. all.Select(r => RunDto.Of(r, false))]);
    }
}

public sealed record GetRunQuery(string Company, int Year, int Month) : IQuery<Result<RunDto>>;

public sealed class GetRunHandler(IReadRepository<DepreciationRun> runs) : IQueryHandler<GetRunQuery, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(GetRunQuery query, CancellationToken ct)
    {
        if (RunKeys.Check(query.Year, query.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        return await runs.FirstOrDefaultAsync(new RunOfMonthSpec(query.Company.Trim().ToUpperInvariant(), query.Year, query.Month), ct) is { } run
            ? RunDto.Of(run, true)
            : Result<RunDto>.NotFound($"There is no depreciation run for {query.Year}-{query.Month:00}.");
    }
}

public sealed record OpenRunCommand(string Company, int Year, int Month) : ICommand<Result<RunDto>>;

/// <summary>Opens the run of a month. The first run of a company may be for any month that has begun; each later one is for the month after the latest, so no month is skipped.</summary>
public sealed class OpenRunHandler(IRepository<DepreciationRun> runs, CompanyDirectory companies, TimeProvider clock) : ICommandHandler<OpenRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(OpenRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RunDto>();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var month = new DateOnly(command.Year, command.Month, 1);
        if (month > today) return Result<RunDto>.Invalid(new ValidationError("month", "A month that has not begun cannot be depreciated."));
        if (await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company.Value.Code, command.Year, command.Month, false), ct) is not null)
            return Result<RunDto>.Conflict($"There is already a depreciation run for {command.Year}-{command.Month:00}.");
        if (await runs.FirstOrDefaultAsync(new LatestRunSpec(company.Value.Code), ct) is { } latest)
        {
            var next = new DateOnly(latest.Year, latest.Month, 1).AddMonths(1);
            if (month != next) return Result<RunDto>.Conflict($"The next run is for {next.Year}-{next.Month:00}, the month after the latest run ({latest.Year}-{latest.Month:00}).");
        }
        var run = DepreciationRun.Open(company.Value.Code, command.Year, command.Month, company.Value.BaseCurrency);
        await runs.AddAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

public sealed record CalculateRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>Works out the month's depreciation of every active asset again. Not after approval.</summary>
public sealed class CalculateRunHandler(IRepository<DepreciationRun> runs, IReadRepository<Asset> assets, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CalculateRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(CalculateRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company, command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no depreciation run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status is RunStatus.Approved or RunStatus.Posted) return Result<RunDto>.Conflict("An approved run is locked and cannot be calculated again.");

        run.Calculate(await assets.ListAsync(new AssetsOfCompanySpec(company, null, AssetStatus.Active), ct), access.UserId, clock.GetUtcNow());
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

public sealed record ApproveRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>Approves a calculated run, if the assets are as they were when it was calculated. Someone other than the person who calculated it.</summary>
public sealed class ApproveRunHandler(IRepository<DepreciationRun> runs, IReadRepository<Asset> assets, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<ApproveRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(ApproveRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company, command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no depreciation run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status != RunStatus.Calculated) return Result<RunDto>.Conflict(run.Status == RunStatus.Draft ? "Calculate the run first." : "The run is already approved.");

        // The register may have changed since the calculation; what is approved must be what the register says now.
        var again = DepreciationRun.Open(company, command.Year, command.Month, run.Currency);
        again.Calculate(await assets.ListAsync(new AssetsOfCompanySpec(company, null, AssetStatus.Active), ct), null, clock.GetUtcNow());
        if (!again.Lines.Select(l => (l.AssetNumber, l.Amount)).SequenceEqual(run.Lines.OrderBy(l => l.AssetNumber).Select(l => (l.AssetNumber, l.Amount))))
            return Result<RunDto>.Conflict("The asset register changed after the calculation. Calculate the run again.");

        run.Approve(access.UserId, clock.GetUtcNow());
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

public sealed record DeleteRunCommand(string Company, int Year, int Month) : ICommand<Result>;

public sealed class DeleteRunHandler(IRepository<DepreciationRun> runs) : ICommandHandler<DeleteRunCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(command.Company.Trim().ToUpperInvariant(), command.Year, command.Month), ct);
        if (run is null) return Result.NotFound($"There is no depreciation run for {command.Year}-{command.Month:00}.");
        if (run.Status is RunStatus.Approved or RunStatus.Posted) return Result.Conflict("An approved run is kept.");
        await runs.DeleteAsync(run, ct);
        return Result.Success();
    }
}
