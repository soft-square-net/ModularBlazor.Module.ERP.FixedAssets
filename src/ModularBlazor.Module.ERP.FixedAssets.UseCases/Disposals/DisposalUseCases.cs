using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Core;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Disposals;

public sealed record FiguresDto(decimal Cost, decimal Accumulated, decimal CatchUp, decimal BookValue, decimal Proceeds, decimal GainOrLoss)
{
    public static FiguresDto Of(DisposalFigures f) => new(f.Cost, f.Accumulated, f.CatchUp, f.BookValue, f.Proceeds, f.GainOrLoss);
}

public sealed record DisposalDto(
    string CompanyCode, string AssetNumber, string ClassCode, string Kind, DateOnly Date, string Currency, decimal Cost, decimal Accumulated, decimal CatchUp, decimal BookValue,
    decimal Proceeds, decimal GainOrLoss, string? Note, int Version, string LedgerStatus, string? LedgerEntry, string? LedgerCode, string? LedgerReason)
{
    public static DisposalDto Of(AssetDisposal d) => new(d.CompanyCode, d.AssetNumber, d.ClassCode, d.Kind == DisposalKind.Scrap ? "scrap" : "sale", d.Date, d.Currency, d.Cost, d.Accumulated,
        d.CatchUp, d.BookValue, d.Proceeds, d.GainOrLoss, d.Note, d.Version, d.LedgerStatus.ToString().ToLowerInvariant(), d.LedgerEntry, d.LedgerCode, d.LedgerReason);
}

/// <param name="Kind">"sale" or "scrap".</param>
public sealed record DisposalInput(string? Kind, DateOnly Date, decimal Proceeds, string? Note);

internal static class DisposalWords
{
    public static DisposalKind Kind(string? word) => (word ?? "sale").Trim().ToLowerInvariant() switch
    {
        "" or "sale" => DisposalKind.Sale,
        "scrap" => DisposalKind.Scrap,
        _ => throw new DomainException("A disposal is a sale or a scrap.")
    };
}

/// <summary>What the posting request of a disposal holds. Each role is of its own side as the company's rule gives it; a negative amount takes the other side.</summary>
public static class DisposalRequests
{
    public const string DocumentType = "asset-disposal";

    public static string IdOf(AssetDisposal d) => $"{d.CompanyCode}:{d.AssetNumber}";

    /// <summary>
    /// <c>depreciation-expense</c> (debit side) the catch-up; <c>accumulated-depreciation</c> (credit side) the catch-up, and minus all the depreciation taken back;
    /// <c>asset-cost</c> (debit side) minus the cost; <c>disposal-proceeds</c> (debit side) the proceeds; <c>loss-on-disposal</c> (debit side) or <c>gain-on-disposal</c> (credit side).
    /// All lines carry the class code as cost centre label. Zero amounts are left out. The lines balance by construction.
    /// </summary>
    public static IReadOnlyList<PostingLine> Lines(AssetDisposal d)
    {
        var gainOrLoss = d.GainOrLoss;
        List<PostingLine> lines =
        [
            new(LedgerRequests.ExpenseRole, d.CatchUp, d.ClassCode),
            new(LedgerRequests.AccumulatedRole, d.CatchUp, d.ClassCode),
            new(LedgerRequests.AccumulatedRole, -d.Accumulated, d.ClassCode),
            new("asset-cost", -d.Cost, d.ClassCode),
            new("disposal-proceeds", d.Proceeds, d.ClassCode),
            new(gainOrLoss < 0 ? "loss-on-disposal" : "gain-on-disposal", Math.Abs(gainOrLoss), d.ClassCode)
        ];
        return [.. lines.Where(l => l.Amount != 0)];
    }

    public static void Send(IIntegrationEvents events, AssetDisposal d, int attempt) =>
        events.Publish(FixedAssetsEvents.PostingRequested,
            new PostingRequested(new DocumentRef(LedgerRequests.SourceModule, DocumentType, IdOf(d), attempt), d.CompanyCode, d.Date, d.Currency, 1m, Lines(d),
                $"Disposal of asset {d.AssetNumber}"),
            $"{DocumentType}:{IdOf(d)}");
}

internal static class Latest
{
    public static async Task<(int, int)?> ApprovedRunAsync(IReadRepository<DepreciationRun> runs, string company, CancellationToken ct) =>
        await runs.FirstOrDefaultAsync(new LatestApprovedRunSpec(company), ct) is { } run ? (run.Year, run.Month) : null;
}

public sealed record PreviewDisposalQuery(string Company, string Number, DateOnly Date, decimal Proceeds) : IQuery<Result<FiguresDto>>;

/// <summary>The figures a disposal would come to, without saving anything.</summary>
public sealed class PreviewDisposalHandler(IReadRepository<Asset> assets, IReadRepository<DepreciationRun> runs) : IQueryHandler<PreviewDisposalQuery, Result<FiguresDto>>
{
    public async ValueTask<Result<FiguresDto>> Handle(PreviewDisposalQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var asset = await assets.FirstOrDefaultAsync(new AssetByNumberSpec(company, query.Number.Trim().ToUpperInvariant()), ct);
        if (asset is null) return Result<FiguresDto>.NotFound($"There is no asset {query.Number} in {query.Company}.");
        try { return FiguresDto.Of(Disposal.Figures(asset, query.Date, query.Proceeds, await Latest.ApprovedRunAsync(runs, company, ct))); }
        catch (DomainException e) { return Result<FiguresDto>.Conflict(e.Message); }
    }
}

public sealed record ListDisposalsQuery(string Company) : IQuery<Result<IReadOnlyList<DisposalDto>>>;

public sealed class ListDisposalsHandler(IReadRepository<AssetDisposal> disposals, CompanyDirectory companies) : IQueryHandler<ListDisposalsQuery, Result<IReadOnlyList<DisposalDto>>>
{
    public async ValueTask<Result<IReadOnlyList<DisposalDto>>> Handle(ListDisposalsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<DisposalDto>>();
        return Result<IReadOnlyList<DisposalDto>>.Success([.. (await disposals.ListAsync(new DisposalsOfCompanySpec(company.Value.Code), ct)).Select(DisposalDto.Of)]);
    }
}

public sealed record GetDisposalQuery(string Company, string Number) : IQuery<Result<DisposalDto>>;

public sealed class GetDisposalHandler(IReadRepository<AssetDisposal> disposals) : IQueryHandler<GetDisposalQuery, Result<DisposalDto>>
{
    public async ValueTask<Result<DisposalDto>> Handle(GetDisposalQuery query, CancellationToken ct) =>
        await disposals.FirstOrDefaultAsync(new DisposalOfAssetSpec(query.Company.Trim().ToUpperInvariant(), query.Number.Trim().ToUpperInvariant()), ct) is { } d
            ? DisposalDto.Of(d)
            : Result<DisposalDto>.NotFound($"Asset {query.Number} has not been disposed of.");
}

public sealed record DisposeAssetCommand(string Company, string Number, int Version, DisposalInput Input) : ICommand<Result<DisposalDto>>;

/// <summary>
/// Disposes of an asset: it becomes Disposed, the disposal keeps the figures, and the entry is asked of Finance, all in one transaction (the request is published first, so the
/// save writes it). The date cannot be in the future or before a month a depreciation run already covers.
/// </summary>
public sealed class DisposeAssetHandler(
    IRepository<Asset> assets, IRepository<AssetDisposal> disposals, IReadRepository<DepreciationRun> runs, CompanyDirectory companies, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<DisposeAssetCommand, Result<DisposalDto>>
{
    public async ValueTask<Result<DisposalDto>> Handle(DisposeAssetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DisposalDto>();
        var code = company.Value.Code;
        var asset = await assets.FirstOrDefaultAsync(new AssetByNumberSpec(code, command.Number.Trim().ToUpperInvariant()), ct);
        if (asset is null) return Result<DisposalDto>.NotFound($"There is no asset {command.Number} in {command.Company}.");
        if (asset.Version != command.Version) return Result<DisposalDto>.Conflict(Stale.Message($"The asset {asset.Number}"));
        if (asset.Status == AssetStatus.Disposed) return Result<DisposalDto>.Conflict($"The asset {asset.Number} is already disposed.");
        if (command.Input.Date > DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)) return Result<DisposalDto>.Invalid(new ValidationError("date", "The disposal cannot be dated in the future."));

        var kind = DisposalWords.Kind(command.Input.Kind);
        var figures = Disposal.Figures(asset, command.Input.Date, kind == DisposalKind.Scrap ? 0m : command.Input.Proceeds, await Latest.ApprovedRunAsync(runs, code, ct));
        var disposal = AssetDisposal.Create(asset, kind, command.Input.Date, figures, company.Value.BaseCurrency, command.Input.Note);
        var attempt = disposal.SendToLedger();
        DisposalRequests.Send(events, disposal, attempt);

        asset.Dispose();
        await disposals.AddAsync(disposal, ct);   // one save (the repositories share the context): the new status, the disposal and the outbox row together
        return DisposalDto.Of(disposal);
    }
}

public sealed record PostDisposalCommand(string Company, string Number, int Version) : ICommand<Result<DisposalDto>>;

/// <summary>Sends a refused disposal to Finance again (after the accountant fixed the rule or reopened the period).</summary>
public sealed class PostDisposalHandler(IRepository<AssetDisposal> disposals, IIntegrationEvents events) : ICommandHandler<PostDisposalCommand, Result<DisposalDto>>
{
    public async ValueTask<Result<DisposalDto>> Handle(PostDisposalCommand command, CancellationToken ct)
    {
        var disposal = await disposals.FirstOrDefaultAsync(new DisposalOfAssetSpec(command.Company.Trim().ToUpperInvariant(), command.Number.Trim().ToUpperInvariant()), ct);
        if (disposal is null) return Result<DisposalDto>.NotFound($"Asset {command.Number} has not been disposed of.");
        if (disposal.Version != command.Version) return Result<DisposalDto>.Conflict(Stale.Message("The disposal"));
        if (disposal.LedgerStatus == LedgerStatus.Posted) return Result<DisposalDto>.Conflict("The disposal is already booked in Finance.");
        if (disposal.LedgerStatus == LedgerStatus.Pending) return Result<DisposalDto>.Conflict("The disposal was sent to Finance and is waiting for its answer.");
        var attempt = disposal.SendToLedger();
        DisposalRequests.Send(events, disposal, attempt);
        await disposals.UpdateAsync(disposal, ct);
        return DisposalDto.Of(disposal);
    }
}
