using System.Text.Json;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data;
using ModularBlazor.Module.ERP.FixedAssets.UseCases;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Disposals;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Dashboard;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Reports;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

namespace ModularBlazor.Module.ERP.FixedAssets.IntegrationTests.Data;

/// <summary>Disposing of an asset on a real PostgreSQL with the platform's real outbox.</summary>
public sealed class DisposalTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 4, 25, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private static EfRepository<T> Repo<T>(FixedAssetsDbContext c) where T : class, IAggregateRoot => new(c);

    private static IntegrationEvents<FixedAssetsDbContext> EventsOf(FixedAssetsDbContext c) =>
        new(c, new IntegrationEventContext(), new IntegrationEventsSettings<FixedAssetsDbContext>(new IntegrationEventsOptions { Source = "erp-fixedassets" }));

    private async Task<FixedAssetsDbContext> WithVanAsync(string tenant, bool approvedRunFeb = true)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        var van = Asset.Create("HQ", "A1", new("Van", null, "VEH", 60_000m, 0m, new DateOnly(2026, 3, 15), new(DepreciationMethod.StraightLine, 60, 0), null, null, null));
        context.Add(van);
        await context.SaveChangesAsync(Ct);
        if (approvedRunFeb)
        {
            var run = DepreciationRun.Open("HQ", 2027, 2, "EGP");
            run.Calculate([van], "ann", new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero));
            run.Approve("bob", new DateTimeOffset(2027, 3, 2, 0, 0, 0, TimeSpan.Zero));
            context.Add(run);
            await context.SaveChangesAsync(Ct);
        }
        return context;
    }

    private static DisposeAssetHandler Dispose(FixedAssetsDbContext c) =>
        new(Repo<Asset>(c), Repo<AssetDisposal>(c), Repo<DepreciationRun>(c), new CompanyDirectory(Repo<CompanyCopy>(c), new NoCompanies()), EventsOf(c), new Clock());

    private static DisposalInput Sale(string date = "2027-04-20", decimal proceeds = 50_000m) => new("sale", DateOnly.Parse(date), proceeds, "Sold to a customer");

    [Fact]
    public async Task DisposingMarksTheAssetKeepsTheFiguresAndWritesOneRequestToTheOutbox()
    {
        await using var context = await WithVanAsync("disp1");
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);

        var result = await Dispose(context).Handle(new DisposeAssetCommand("hq", "a1", 0, Sale()), Ct);
        context.ChangeTracker.Clear();

        result.IsSuccess.ShouldBeTrue();
        (result.Value.Accumulated, result.Value.CatchUp, result.Value.BookValue, result.Value.GainOrLoss, result.Value.LedgerStatus).ShouldBe((14_000m, 2_000m, 46_000m, 4_000m, "pending"));
        (await database.For("disp1").Assets.SingleAsync(Ct)).Status.ShouldBe(AssetStatus.Disposed);
        (await database.For("disp1").Disposals.CountAsync(Ct)).ShouldBe(1);
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).ToListAsync(Ct);
        rows.Select(m => m.Type).ToArray().ShouldBe([FixedAssetsEvents.PostingRequested]);
        var body = JsonSerializer.Deserialize<IntegrationEnvelope>(rows[0].Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<PostingRequested>();
        (body.Document.DocumentType, body.Document.DocumentId, body.Date, body.Lines.Count).ShouldBe(("asset-disposal", "HQ:A1", new DateOnly(2027, 4, 20), 6));
    }

    [Fact]
    public async Task ADisposedAssetCannotBeDisposedAgainOrChangedAndItsDateMustBeSensible()
    {
        await using var context = await WithVanAsync("disp2");
        var handler = Dispose(context);

        var stale = await handler.Handle(new DisposeAssetCommand("hq", "A1", 9, Sale()), Ct);
        var future = await handler.Handle(new DisposeAssetCommand("hq", "A1", 0, Sale("2027-05-01")), Ct);
        var covered = await Record.ExceptionAsync(async () => await handler.Handle(new DisposeAssetCommand("hq", "A1", 0, Sale("2027-01-10")), Ct));
        var missing = await handler.Handle(new DisposeAssetCommand("hq", "ZZ", 0, Sale()), Ct);
        var ok = await handler.Handle(new DisposeAssetCommand("hq", "A1", 0, Sale()), Ct);
        var again = await handler.Handle(new DisposeAssetCommand("hq", "A1", ok.Value is null ? 0 : 1, Sale()), Ct);

        stale.Status.ShouldBe(ResultStatus.Conflict);
        future.Status.ShouldBe(ResultStatus.Invalid);
        covered.ShouldBeOfType<soft.square.net.WebApi.SharedKernel.DomainException>();
        missing.Status.ShouldBe(ResultStatus.NotFound);
        ok.IsSuccess.ShouldBeTrue();
        again.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task FinancesAnswersBookOrRefuseTheDisposalAndARefusedOneIsSentAgain()
    {
        await using var context = await WithVanAsync("disp3");
        await Dispose(context).Handle(new DisposeAssetCommand("hq", "A1", 0, Sale()), Ct);
        IntegrationEnvelope Answer(string type, object data) => new(Guid.NewGuid(), type, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));
        var doc = new DocumentRef("erp-fixedassets", "asset-disposal", "HQ:A1", 1);

        await new PostingRejectedHandler(Repo<DepreciationRun>(context), Repo<AssetDisposal>(context)).HandleAsync(Answer(FixedAssetsEvents.PostingRejected, new PostingRejected(doc, "HQ", "no-rule", "No rule for asset-cost.")), Ct);
        await context.SaveChangesAsync(Ct);
        var refused = (await new GetDisposalHandler(Repo<AssetDisposal>(context)).Handle(new GetDisposalQuery("hq", "a1"), Ct)).Value;
        var again = (await new PostDisposalHandler(Repo<AssetDisposal>(context), EventsOf(context)).Handle(new PostDisposalCommand("hq", "A1", refused.Version), Ct)).Value;
        await new EntryPostedHandler(Repo<DepreciationRun>(context), Repo<AssetDisposal>(context), EventsOf(context))
            .HandleAsync(Answer(FixedAssetsEvents.EntryPosted, new EntryPosted(doc with { Version = 2 }, "HQ", "JE-5", new DateOnly(2027, 4, 20))), Ct);
        await context.SaveChangesAsync(Ct);
        var booked = (await new GetDisposalHandler(Repo<AssetDisposal>(context)).Handle(new GetDisposalQuery("hq", "A1"), Ct)).Value;

        (refused.LedgerStatus, refused.LedgerCode).ShouldBe(("rejected", "no-rule"));
        again.LedgerStatus.ShouldBe("pending");
        (booked.LedgerStatus, booked.LedgerEntry).ShouldBe(("posted", "JE-5"));
    }

    [Fact]
    public async Task ThePreviewShowsTheFiguresWithoutSavingAndADisposedAssetIsLeftOutOfARun()
    {
        await using var context = await WithVanAsync("disp4");
        var preview = await new PreviewDisposalHandler(Repo<Asset>(context), Repo<DepreciationRun>(context)).Handle(new PreviewDisposalQuery("hq", "A1", new DateOnly(2027, 4, 20), 50_000m), Ct);
        (await database.For("disp4").Disposals.CountAsync(Ct)).ShouldBe(0);
        await Dispose(context).Handle(new DisposeAssetCommand("hq", "A1", 0, Sale()), Ct);

        var next = DepreciationRun.Open("HQ", 2027, 3, "EGP");
        next.Calculate(await Repo<Asset>(context).ListAsync(new AssetsOfCompanySpec("HQ", null, null), Ct), "ann", DateTimeOffset.UtcNow);

        preview.Value.GainOrLoss.ShouldBe(4_000m);
        next.Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheDashboardShowsTheFiguresOfARegisterWithAssetsAndTheReportsMatchIt()
    {
        await using var context = await WithVanAsync("disp5");   // van from 2026-03, run for 2027-02 approved
        var clock = new Clock();   // 2027-04-25
        var dashboard = await new GetDashboardHandler(new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), Repo<Asset>(context), Repo<AssetDisposal>(context),
            Repo<DepreciationRun>(context), clock).Handle(new GetDashboardQuery("hq"), Ct);
        var register = await new GetRegisterHandler(Repo<Asset>(context), Repo<AssetDisposal>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()))
            .Handle(new GetRegisterQuery("hq", 2027, 4), Ct);
        var depreciation = await new GetDepreciationHandler(Repo<DepreciationRun>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()))
            .Handle(new GetDepreciationQuery("hq", 2027), Ct);

        var tiles = dashboard.Value.Tiles.ToDictionary(t => t.Code, t => t.Value);
        tiles["assets"].ShouldBe("1");
        tiles["cost"].ShouldBe("60,000.00 EGP");
        tiles["book-value"].ShouldBe("46,000.00 EGP");        // April 2027 is month 14: 14,000 depreciated
        tiles["depreciation-year"].ShouldBe("1,000.00 EGP");   // only February is an approved run
        tiles["last-run"].ShouldBe("2027-02");
        register.Value.BookValue.ShouldBe(46_000m);
        (depreciation.Value.Total, depreciation.Value.Months[1].Run).ShouldBe((1_000m, true));
    }
}
