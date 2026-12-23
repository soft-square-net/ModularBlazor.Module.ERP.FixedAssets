using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

// The messages as Finance reads and writes them (its own copy of them). A shape never changes.

public sealed record DocumentRef(string SourceModule, string DocumentType, string DocumentId, int Version);

/// <param name="Amount">In the request's currency; positive is the side of the company's posting rule, negative takes back.</param>
public sealed record PostingLine(string Role, decimal Amount, string? CostCentre = null);

/// <summary><c>erp-fixedassets.posting-requested.v1</c>.</summary>
public sealed record PostingRequested(
    DocumentRef Document, string CompanyCode, DateOnly Date, string Currency, decimal ExchangeRate, IReadOnlyList<PostingLine> Lines, string? Description = null);

/// <summary><c>erp-finance.entry-posted.v1</c>.</summary>
public sealed record EntryPosted(DocumentRef Document, string CompanyCode, string EntryNumber, DateOnly Date);

/// <summary><c>erp-finance.posting-rejected.v1</c>.</summary>
public sealed record PostingRejected(DocumentRef Document, string CompanyCode, string Code, string Reason);

/// <summary>
/// What an approved run asks of Finance: for each asset class, the month's depreciation as amounts by role, never accounts. The company's posting rules for the document type
/// <c>asset-depreciation</c> say which account each role is, so the accountant chooses them (one pair of accounts, or the roles may be given per class by the cost centre label):
/// <list type="bullet">
/// <item><c>depreciation-expense</c> (debit) and <c>accumulated-depreciation</c> (credit), one line each per class, with the class code as the cost centre label.</item>
/// </list>
/// </summary>
public static class LedgerRequests
{
    public const string SourceModule = "erp-fixedassets";
    public const string DocumentType = "asset-depreciation";
    public const string ExpenseRole = "depreciation-expense";
    public const string AccumulatedRole = "accumulated-depreciation";

    public static string IdOf(DepreciationRun run) => $"{run.CompanyCode}-{run.Year}-{run.Month:00}";

    public static DateOnly DateOf(DepreciationRun run) => new DateOnly(run.Year, run.Month, 1).AddMonths(1).AddDays(-1);

    /// <summary>Two lines per class; empty when there is nothing to book.</summary>
    public static IReadOnlyList<PostingLine> Lines(DepreciationRun run) =>
        [.. run.ClassTotals.Where(c => c.Amount != 0).SelectMany(c => new[] { new PostingLine(ExpenseRole, c.Amount, c.ClassCode), new PostingLine(AccumulatedRole, c.Amount, c.ClassCode) })];

    /// <summary>Publishes the booked run's totals per class (for Reporting's dashboard). The platform saves it with the inbox row.</summary>
    public static void PublishPosted(IIntegrationEvents events, DepreciationRun run) =>
        events.Publish(FixedAssetsEvents.DepreciationPosted,
            new DepreciationPosted(run.CompanyCode, run.Year, run.Month, run.Currency, run.LedgerEntry ?? "", run.LedgerAttempt, run.Total,
                [.. run.ClassTotals.Select(c => new ClassDepreciation(c.ClassCode, c.Assets, c.Amount))]),
            $"depreciation-posted:{IdOf(run)}");

    public static void Send(IIntegrationEvents events, DepreciationRun run, IReadOnlyList<PostingLine> lines, int attempt) =>
        events.Publish(FixedAssetsEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, DocumentType, IdOf(run), attempt), run.CompanyCode, DateOf(run), run.Currency, 1m, lines,
                $"Depreciation {run.CompanyCode} {run.Year}-{run.Month:00}"),
            $"{DocumentType}:{IdOf(run)}");
}

public sealed record PostRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>
/// Asks Finance to book an approved run (or a refused one again, once the accountant fixed the rule or reopened the period). The request is saved with the run in one transaction.
/// The answer arrives as an event and makes the run Posted.
/// </summary>
public sealed class PostRunHandler(IRepository<DepreciationRun> runs, IIntegrationEvents events) : ICommandHandler<PostRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(PostRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(command.Company.Trim().ToUpperInvariant(), command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no depreciation run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status == RunStatus.Posted) return Result<RunDto>.Conflict("The run is already posted to Finance.");
        if (run.Status != RunStatus.Approved) return Result<RunDto>.Conflict("Approve the run before sending it to Finance.");
        if (run.LedgerStatus == LedgerStatus.Pending) return Result<RunDto>.Conflict("The run was sent to Finance and is waiting for its answer.");

        var lines = LedgerRequests.Lines(run);
        if (lines.Count == 0) return Result<RunDto>.Conflict("There is nothing to book: the run's totals are zero.");
        var attempt = run.SendToLedger();
        LedgerRequests.Send(events, run, lines, attempt);
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

/// <summary>One class's total in a booked run.</summary>
public sealed record ClassDepreciation(string ClassCode, int Assets, decimal Amount);

/// <summary><c>erp-fixedassets.depreciation-posted.v1</c>: a run booked in Finance, totalled per class.</summary>
public sealed record DepreciationPosted(string CompanyCode, int Year, int Month, string Currency, string EntryNumber, int Version, decimal Total, IReadOnlyList<ClassDepreciation> Classes);

/// <summary>Takes <c>erp-finance.entry-posted.v1</c>: the entry for a run or a disposal of this module is written. The platform saves with the inbox row.</summary>
public sealed class EntryPostedHandler(IRepository<DepreciationRun> runs, IRepository<AssetDisposal> disposals, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<EntryPosted>();
        if (await LedgerAnswers.FindAsync(runs, answer.Document, answer.CompanyCode, ct, withLines: true) is { } run)
        {
            if (run.LedgerBooked(answer.Document.Version, answer.EntryNumber)) LedgerRequests.PublishPosted(events, run);
        }
        else if (await LedgerAnswers.FindDisposalAsync(disposals, answer.Document, answer.CompanyCode, ct) is { } disposal) disposal.LedgerBooked(answer.Document.Version, answer.EntryNumber);
    }
}

/// <summary>Takes <c>erp-finance.posting-rejected.v1</c>: Finance refused. The run stays approved and shows why; it can be sent again.</summary>
public sealed class PostingRejectedHandler(IRepository<DepreciationRun> runs, IRepository<AssetDisposal> disposals) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<PostingRejected>();
        if (await LedgerAnswers.FindAsync(runs, answer.Document, answer.CompanyCode, ct) is { } run) run.LedgerRefused(answer.Document.Version, answer.Code, answer.Reason);
        else if (await LedgerAnswers.FindDisposalAsync(disposals, answer.Document, answer.CompanyCode, ct) is { } disposal) disposal.LedgerRefused(answer.Document.Version, answer.Code, answer.Reason);
    }
}

internal static class LedgerAnswers
{
    /// <summary>The run an answer is about, or null for another module's document, a run that is gone, or a malformed answer.</summary>
    public static async Task<DepreciationRun?> FindAsync(IRepository<DepreciationRun> runs, DocumentRef? reference, string? company, CancellationToken ct, bool withLines = false)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || reference.DocumentType != LedgerRequests.DocumentType || string.IsNullOrWhiteSpace(company)) return null;
        // The id is company-year-month; a company code may itself hold hyphens, so read from the end.
        var parts = reference.DocumentId?.Split('-');
        if (parts is not { Length: >= 3 } || !int.TryParse(parts[^2], out var y) || !int.TryParse(parts[^1], out var m)) return null;
        var code = string.Join('-', parts[..^2]);
        if (!string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await runs.FirstOrDefaultAsync(new RunOfMonthSpec(code.ToUpperInvariant(), y, m, withLines), ct);
    }

    /// <summary>The disposal an answer is about (document id company:asset), or null for anything else.</summary>
    public static async Task<AssetDisposal?> FindDisposalAsync(IRepository<AssetDisposal> disposals, DocumentRef? reference, string? company, CancellationToken ct)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || reference.DocumentType != "asset-disposal" || string.IsNullOrWhiteSpace(company)) return null;
        var parts = reference.DocumentId?.Split(':');
        if (parts is not [var code, var number] || !string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await disposals.FirstOrDefaultAsync(new DisposalOfAssetSpec(code.ToUpperInvariant(), number.ToUpperInvariant()), ct);
    }
}
