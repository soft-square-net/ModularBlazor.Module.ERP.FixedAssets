using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

/// <summary>How many events of one type a replay wrote.</summary>
public sealed record ReplayCount(string Event, int Count);

public sealed record ReplayDto(string Company, IReadOnlyList<ReplayCount> Sent);

/// <summary>
/// Sends <c>erp-fixedassets.depreciation-posted.v1</c> again for every run Finance booked, as the run is now, for a module that joined after the run was booked (Reporting).
/// The platform keeps sent events for seven days only, so history cannot be read back: the event is built from the stored run by the same code the booking uses, with the run's
/// own send number as its version. A module that already holds that version ignores it, so a replay is safe to run twice. A run not yet booked has sent no such event and sends none.
/// Nothing changes here.
/// <para>
/// <c>erp-fixedassets.posting-requested.v1</c> is NOT replayed: Finance reads it too and would answer a repeat with a refusal (<c>already-posted</c>) that this module's
/// <see cref="PostingRejectedHandler"/> would then read as an answer about the run. Disposals send no event for Reporting, so there is nothing of them to replay.
/// </para>
/// </summary>
public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

public sealed class ReplayHandler(IRepository<DepreciationRun> runs, CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    /// <summary>Runs per page: each carries its lines, the heaviest part.</summary>
    internal const int PageSize = 12;

    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();

        var sent = 0;
        for (var skip = 0; ; skip += PageSize)
        {
            var batch = await runs.ListAsync(new PostedRunsOfCompanySpec(company.Value.Code, skip, PageSize), ct);
            foreach (var run in batch)
            {
                LedgerRequests.PublishPosted(events, run);
                sent++;
            }
            await runs.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no record changed, so this saves only those
            if (batch.Count < PageSize) break;
        }
        return new ReplayDto(company.Value.Code, [new ReplayCount(FixedAssetsEvents.DepreciationPosted, sent)]);
    }
}
