using System.Text.Json;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data;
using ModularBlazor.Module.ERP.FixedAssets.UseCases;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

namespace ModularBlazor.Module.ERP.FixedAssets.IntegrationTests.Data;

/// <summary>The depreciation run on a real PostgreSQL, with the platform's real integration events (the outbox row is written by the handler's own save).</summary>
public sealed class RunTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 4, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static EfRepository<T> Repo<T>(FixedAssetsDbContext context) where T : class, IAggregateRoot => new(context);

    private static IntegrationEvents<FixedAssetsDbContext> EventsOf(FixedAssetsDbContext context) =>
        new(context, new IntegrationEventContext(), new IntegrationEventsSettings<FixedAssetsDbContext>(new IntegrationEventsOptions { Source = "erp-fixedassets" }));

    private static async Task<FixedAssetsDbContext> WithAssetsAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        var terms = new DepreciationTerms(DepreciationMethod.StraightLine, 60, 0);
        context.Add(Asset.Create("HQ", "A1", new("Van", null, "VEH", 60_000m, 0m, new DateOnly(2026, 3, 1), terms, null, null, null)));
        context.Add(Asset.Create("HQ", "A2", new("Laptop", null, "IT", 24_000m, 0m, new DateOnly(2027, 1, 1), new(DepreciationMethod.StraightLine, 24, 0), null, null, null)));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CompanyDirectory Companies(FixedAssetsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private static Task<Result<RunDto>> OpenAsync(FixedAssetsDbContext c, int year, int month) =>
        new OpenRunHandler(Repo<DepreciationRun>(c), Companies(c), new Clock()).Handle(new OpenRunCommand("hq", year, month), Ct).AsTask();

    private static async Task<RunDto> CalculatedAsync(FixedAssetsDbContext c, int year, int month, string user = "ann")
    {
        var open = await OpenAsync(c, year, month);
        return (await new CalculateRunHandler(Repo<DepreciationRun>(c), Repo<Asset>(c), new Access(user), new Clock())
            .Handle(new CalculateRunCommand("hq", year, month, open.Value.Version), Ct)).Value;
    }

    [Fact]
    public async Task ARunIsCalculatedPerAssetAndTotalledPerClass()
    {
        await using var context = await WithAssetsAsync(database, "run1");

        var run = await CalculatedAsync(context, 2027, 3);

        (run.Status, run.AssetCount, run.Total).ShouldBe(("calculated", 2, 2_000m));
        run.Classes.Select(c => (c.ClassCode, c.Amount)).ToArray().ShouldBe([("IT", 1_000m), ("VEH", 1_000m)]);
        var saved = await database.For("run1").Runs.Include(r => r.Lines).SingleAsync(Ct);
        saved.Lines.Select(l => (l.AssetNumber, l.Amount, l.AccumulatedAfter)).OrderBy(l => l.AssetNumber).ToArray().ShouldBe([("A1", 1_000m, 13_000m), ("A2", 1_000m, 3_000m)]);
    }

    [Fact]
    public async Task RunsFollowOneAnotherAndAMonthIsNotOpenedTwiceOrBeforeItBegins()
    {
        await using var context = await WithAssetsAsync(database, "run2");
        await CalculatedAsync(context, 2027, 2);

        var again = await OpenAsync(context, 2027, 2);
        var skipped = await OpenAsync(context, 2027, 4);
        var future = await OpenAsync(context, 2027, 5);
        var next = await OpenAsync(context, 2027, 3);

        again.Status.ShouldBe(ResultStatus.Conflict);
        skipped.Status.ShouldBe(ResultStatus.Conflict);
        future.Status.ShouldBe(ResultStatus.Invalid);
        next.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task OnlyAnotherPersonApprovesAndOnlyIfTheRegisterIsUnchanged()
    {
        await using var context = await WithAssetsAsync(database, "run3");
        var run = await CalculatedAsync(context, 2027, 3, "ann");
        Task<Result<RunDto>> Approve(string user, int version) =>
            new ApproveRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access(user), new Clock()).Handle(new ApproveRunCommand("hq", 2027, 3, version), Ct).AsTask();

        await Should.ThrowAsync<DomainException>(() => Approve("ann", run.Version));   // the person who calculated it
        context.Add(Asset.Create("HQ", "A3", new("Desk", null, "FUR", 12_000m, 0m, new DateOnly(2027, 2, 1), new(DepreciationMethod.StraightLine, 12, 0), null, null, null)));
        await context.SaveChangesAsync(Ct);
        var changed = await Approve("bob", run.Version);
        var recalculated = (await new CalculateRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access("ann"), new Clock())
            .Handle(new CalculateRunCommand("hq", 2027, 3, run.Version), Ct)).Value;
        var ok = await Approve("bob", recalculated.Version);

        changed.Status.ShouldBe(ResultStatus.Conflict);
        (ok.Value.Status, ok.Value.ApprovedBy, ok.Value.Total).ShouldBe(("approved", "bob", 3_000m));
    }

    [Fact]
    public async Task PostingWritesOneRequestToTheOutboxAndFinancesAnswerPostsTheRun()
    {
        await using var context = await WithAssetsAsync(database, "run4");
        var run = await CalculatedAsync(context, 2027, 3, "ann");
        var approved = (await new ApproveRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access("bob"), new Clock())
            .Handle(new ApproveRunCommand("hq", 2027, 3, run.Version), Ct)).Value;
        var post = new PostRunHandler(Repo<DepreciationRun>(context), EventsOf(context));
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);   // other tests share the database

        var sent = (await post.Handle(new PostRunCommand("hq", 2027, 3, approved.Version), Ct)).Value;
        var twice = await post.Handle(new PostRunCommand("hq", 2027, 3, sent.Version), Ct);
        context.ChangeTracker.Clear();

        sent.LedgerStatus.ShouldBe("pending");
        twice.Status.ShouldBe(ResultStatus.Conflict);
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).ToListAsync(Ct);
        rows.Select(m => m.Type).ToArray().ShouldBe([FixedAssetsEvents.PostingRequested]);
        var body = JsonSerializer.Deserialize<IntegrationEnvelope>(rows[0].Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<PostingRequested>();
        (body.Document.DocumentType, body.Document.DocumentId, body.Date, body.Lines.Count).ShouldBe(("asset-depreciation", "HQ-2027-03", new DateOnly(2027, 3, 31), 4));

        var answer = new IntegrationEnvelope(Guid.NewGuid(), FixedAssetsEvents.EntryPosted, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            JsonSerializer.SerializeToElement(new EntryPosted(new DocumentRef("erp-fixedassets", "asset-depreciation", "HQ-2027-03", 1), "HQ", "JE-9", new DateOnly(2027, 3, 31)), IntegrationEnvelope.JsonOptions));
        await new EntryPostedHandler(Repo<DepreciationRun>(context), Repo<AssetDisposal>(context), EventsOf(context)).HandleAsync(answer, Ct);
        await context.SaveChangesAsync(Ct);
        var posted = (await new GetRunHandler(Repo<DepreciationRun>(context)).Handle(new GetRunQuery("hq", 2027, 3), Ct)).Value;
        (posted.Status, posted.LedgerStatus, posted.LedgerEntry).ShouldBe(("posted", "posted", "JE-9"));

        // Booking the run also tells Reporting: one event with the totals per class, written by the inbox handler's own save.
        context.ChangeTracker.Clear();
        var written = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).ToListAsync(Ct);
        written.Select(m => m.Type).ToArray().ShouldBe([FixedAssetsEvents.PostingRequested, FixedAssetsEvents.DepreciationPosted]);
        var posted2 = JsonSerializer.Deserialize<IntegrationEnvelope>(written[1].Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<DepreciationPosted>();
        (posted2.CompanyCode, posted2.Year, posted2.Month, posted2.EntryNumber, posted2.Total, posted2.Version).ShouldBe(("HQ", 2027, 3, "JE-9", 2_000m, 1));
        posted2.Classes.Select(c => (c.ClassCode, c.Amount)).ToArray().ShouldBe([("IT", 1_000m), ("VEH", 1_000m)]);
    }

    [Fact]
    public async Task ARefusalLeavesTheRunApprovedWithTheReasonAndItCanBeSentAgain()
    {
        await using var context = await WithAssetsAsync(database, "run5");
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);   // other tests share the database
        var run = await CalculatedAsync(context, 2027, 3, "ann");
        var approved = (await new ApproveRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access("bob"), new Clock())
            .Handle(new ApproveRunCommand("hq", 2027, 3, run.Version), Ct)).Value;
        await new PostRunHandler(Repo<DepreciationRun>(context), EventsOf(context)).Handle(new PostRunCommand("hq", 2027, 3, approved.Version), Ct);

        var refusal = new IntegrationEnvelope(Guid.NewGuid(), FixedAssetsEvents.PostingRejected, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            JsonSerializer.SerializeToElement(new PostingRejected(new DocumentRef("erp-fixedassets", "asset-depreciation", "HQ-2027-03", 1), "HQ", "period-closed", "The period is closed."), IntegrationEnvelope.JsonOptions));
        await new PostingRejectedHandler(Repo<DepreciationRun>(context), Repo<AssetDisposal>(context)).HandleAsync(refusal, Ct);
        await context.SaveChangesAsync(Ct);
        var refused = (await new GetRunHandler(Repo<DepreciationRun>(context)).Handle(new GetRunQuery("hq", 2027, 3), Ct)).Value;
        var again = await new PostRunHandler(Repo<DepreciationRun>(context), EventsOf(context)).Handle(new PostRunCommand("hq", 2027, 3, refused.Version), Ct);

        (refused.Status, refused.LedgerStatus, refused.LedgerCode).ShouldBe(("approved", "rejected", "period-closed"));
        again.Value.LedgerStatus.ShouldBe("pending");
        context.ChangeTracker.Clear();
        (await context.Set<OutboxMessage>().CountAsync(m => !before.Contains(m.Id), Ct)).ShouldBe(2);
    }

    [Fact]
    public async Task ADraftIsDiscardedButAnApprovedRunIsKept()
    {
        await using var context = await WithAssetsAsync(database, "run6");
        var run = await CalculatedAsync(context, 2027, 3, "ann");
        var delete = new DeleteRunHandler(Repo<DepreciationRun>(context));
        await new ApproveRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access("bob"), new Clock()).Handle(new ApproveRunCommand("hq", 2027, 3, run.Version), Ct);

        var kept = await delete.Handle(new DeleteRunCommand("hq", 2027, 3), Ct);

        kept.Status.ShouldBe(ResultStatus.Conflict);
        await using var other = await WithAssetsAsync(database, "run7");
        await CalculatedAsync(other, 2027, 3);
        (await new DeleteRunHandler(Repo<DepreciationRun>(other)).Handle(new DeleteRunCommand("hq", 2027, 3), Ct)).IsSuccess.ShouldBeTrue();
        (await database.For("run7").Runs.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task ReplaySendsTheBookedRunsAgainAndNothingForARunFinanceHasNotBooked()
    {
        await using var context = await WithAssetsAsync(database, "run8");
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);   // other tests share the database
        async Task<RunDto> ApprovedAsync(int month)
        {
            var run = await CalculatedAsync(context, 2027, month, "ann");
            return (await new ApproveRunHandler(Repo<DepreciationRun>(context), Repo<Asset>(context), new Access("bob"), new Clock()).Handle(new ApproveRunCommand("hq", 2027, month, run.Version), Ct)).Value;
        }
        var march = await ApprovedAsync(3);
        await new PostRunHandler(Repo<DepreciationRun>(context), EventsOf(context)).Handle(new PostRunCommand("hq", 2027, 3, march.Version), Ct);
        var booked = new IntegrationEnvelope(Guid.NewGuid(), FixedAssetsEvents.EntryPosted, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            JsonSerializer.SerializeToElement(new EntryPosted(new DocumentRef("erp-fixedassets", "asset-depreciation", "HQ-2027-03", 1), "HQ", "JE-9", new DateOnly(2027, 3, 31)), IntegrationEnvelope.JsonOptions));
        await new EntryPostedHandler(Repo<DepreciationRun>(context), Repo<AssetDisposal>(context), EventsOf(context)).HandleAsync(booked, Ct);
        await context.SaveChangesAsync(Ct);
        await ApprovedAsync(4);   // approved, never sent: no event of it exists to replay
        context.ChangeTracker.Clear();
        var already = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).CountAsync(Ct);

        var replay = (await new ReplayHandler(Repo<DepreciationRun>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), EventsOf(context)).Handle(new ReplayCommand("hq"), Ct)).Value;
        context.ChangeTracker.Clear();

        replay.Sent.Select(c => (c.Event, c.Count)).ToArray().ShouldBe([(FixedAssetsEvents.DepreciationPosted, 1)]);
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).OrderBy(m => m.Id).ToListAsync(Ct);
        rows.Count.ShouldBe(already + 1);
        var again = JsonSerializer.Deserialize<IntegrationEnvelope>(rows[^1].Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<DepreciationPosted>();
        (rows[^1].Type, again.Month, again.EntryNumber, again.Total, again.Version).ShouldBe((FixedAssetsEvents.DepreciationPosted, 3, "JE-9", 2_000m, 1));
    }
}
