using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data;
using ModularBlazor.Module.ERP.FixedAssets.UseCases;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Assets;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Classes;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.IntegrationTests.Data;

/// <summary>Asset classes and the register on a real PostgreSQL built by the module's migrations.</summary>
public sealed class AssetRegisterTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private async Task<FixedAssetsDbContext> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CompanyDirectory Companies(FixedAssetsDbContext c) => new(new EfRepository<CompanyCopy>(c), new NoCompanies());

    private static ClassInput Vehicles(int months = 60) => new("Vehicles", "مركبات", "straight-line", months, 0);

    private static AssetInput Van(string classCode = "veh", decimal cost = 100_000m) =>
        new("Delivery van", "سيارة توصيل", classCode, cost, 10_000m, new DateOnly(2026, 3, 1), null, null, null, "Cairo", "BILL-7", null);

    private static async Task<Result<ClassDto>> AddClassAsync(FixedAssetsDbContext c, string code = "VEH", ClassInput? input = null) =>
        await new CreateClassHandler(new EfRepository<AssetClass>(c), Companies(c)).Handle(new CreateClassCommand("hq", code, input ?? Vehicles()), Ct);

    private static async Task<Result<AssetDto>> AddAssetAsync(FixedAssetsDbContext c, string number, AssetInput input) =>
        await new CreateAssetHandler(new EfRepository<Asset>(c), new EfRepository<AssetClass>(c), Companies(c)).Handle(new CreateAssetCommand("HQ", number, input), Ct);

    [Fact]
    public async Task AClassIsSavedWithItsTermsAndACodeIsNotUsedTwice()
    {
        await using var context = await TenantAsync("reg1");

        var first = await AddClassAsync(context);
        var again = await AddClassAsync(context);

        first.IsSuccess.ShouldBeTrue();
        (first.Value.Code, first.Value.Method, first.Value.LifeMonths).ShouldBe(("VEH", "straight-line", 60));
        again.Status.ShouldBe(ResultStatus.Conflict);
        (await database.For("reg1").AssetClasses.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task AClassOfAnUnknownCompanyIsNotFound()
    {
        await using var context = database.For("reg2");

        var result = await new CreateClassHandler(new EfRepository<AssetClass>(context), Companies(context)).Handle(new CreateClassCommand("NOPE", "VEH", Vehicles()), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AnAssetTakesTheTermsOfItsClassAndKeepsThemWhenTheClassChanges()
    {
        await using var context = await TenantAsync("reg3");
        await AddClassAsync(context);

        var asset = await AddAssetAsync(context, "a-1", Van());
        var update = await new UpdateClassHandler(new EfRepository<AssetClass>(context)).Handle(new UpdateClassCommand("HQ", "VEH", 0, Vehicles(36), true), Ct);

        asset.IsSuccess.ShouldBeTrue();
        (asset.Value.Number, asset.Value.LifeMonths, asset.Value.Method).ShouldBe(("A-1", 60, "straight-line"));
        update.Value.LifeMonths.ShouldBe(36);
        var saved = await database.For("reg3").Assets.SingleAsync(Ct);
        (saved.LifeMonths, saved.Cost, saved.InServiceDate, saved.Location).ShouldBe((60, 100_000m, new DateOnly(2026, 3, 1), "Cairo"));
    }

    [Fact]
    public async Task AnAssetNeedsAnActiveClassOfItsCompanyAndAUniqueNumber()
    {
        await using var context = await TenantAsync("reg4");
        await AddClassAsync(context);
        await AddClassAsync(context, "OLD");
        await new UpdateClassHandler(new EfRepository<AssetClass>(context)).Handle(new UpdateClassCommand("HQ", "OLD", 0, Vehicles(), false), Ct);

        var noClass = await AddAssetAsync(context, "A1", Van("nope"));
        var inactive = await AddAssetAsync(context, "A1", Van("old"));
        var ok = await AddAssetAsync(context, "A1", Van());
        var twice = await AddAssetAsync(context, "a1", Van());

        noClass.Status.ShouldBe(ResultStatus.Invalid);
        inactive.Status.ShouldBe(ResultStatus.Invalid);
        ok.IsSuccess.ShouldBeTrue();
        twice.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task UpdatingAnAssetChecksTheVersionAndKeepsItsOwnTermsWhenTheFormLeavesThemOut()
    {
        await using var context = await TenantAsync("reg5");
        await AddClassAsync(context);
        await AddAssetAsync(context, "A1", Van() with { Method = "declining-balance", LifeMonths = 48, RatePercent = 20m });
        var handler = new UpdateAssetHandler(new EfRepository<Asset>(context), new EfRepository<AssetClass>(context));

        var stale = await handler.Handle(new UpdateAssetCommand("HQ", "A1", 5, Van()), Ct);
        var ok = await handler.Handle(new UpdateAssetCommand("HQ", "A1", 0, Van(cost: 120_000m)), Ct);
        var missing = await handler.Handle(new UpdateAssetCommand("HQ", "ZZ", 0, Van()), Ct);

        stale.Status.ShouldBe(ResultStatus.Conflict);
        missing.Status.ShouldBe(ResultStatus.NotFound);
        (ok.Value.Cost, ok.Value.Version, ok.Value.Method, ok.Value.LifeMonths, ok.Value.RatePercent).ShouldBe((120_000m, 1, "declining-balance", 48, 20m));
    }

    [Fact]
    public async Task TheRegisterIsPagedSearchedAndPerTenant()
    {
        await using var context = await TenantAsync("reg6");
        await AddClassAsync(context);
        for (var i = 1; i <= 5; i++) await AddAssetAsync(context, $"A{i}", Van() with { NameEn = i == 3 ? "Forklift" : "Van " + i, NameAr = "أصل " + i });
        await using (var other = await TenantAsync("reg6b")) { await AddClassAsync(other); await AddAssetAsync(other, "B1", Van()); }
        var list = new ListAssetsHandler(new EfRepository<Asset>(context), Companies(context));

        var page2 = await list.Handle(new ListAssetsQuery("HQ", null, null, 2, 2), Ct);
        var found = await list.Handle(new ListAssetsQuery("HQ", "fork", "active", 1, 20), Ct);
        var disposed = await list.Handle(new ListAssetsQuery("HQ", null, "disposed"), Ct);
        var bad = await list.Handle(new ListAssetsQuery("HQ", null, "gone"), Ct);

        page2.Value.Items.Select(a => a.Number).ToArray().ShouldBe(["A3", "A4"]);
        page2.Value.Total.ShouldBe(5);
        found.Value.Items.Select(a => a.Number).ShouldBe(["A3"]);
        disposed.Value.Total.ShouldBe(0);
        bad.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task AnImportSavesAllRowsOrNoneAndSkipsNumbersAlreadyThere()
    {
        await using var context = await TenantAsync("reg7");
        await AddClassAsync(context);
        await AddAssetAsync(context, "A1", Van());
        var import = new ImportAssetsHandler(new EfRepository<Asset>(context), new EfRepository<AssetClass>(context), Companies(context));
        byte[] File(string rows) => System.Text.Encoding.UTF8.GetBytes("Number,Name,Class,Cost,In service\n" + rows);

        var preview = await import.Handle(new ImportAssetsCommand("HQ", File("A1,Van,VEH,10,2026-01-01\nA2,Van,VEH,10,2026-01-01\n"), true), Ct);
        var bad = await import.Handle(new ImportAssetsCommand("HQ", File("A2,Van,VEH,10,2026-01-01\nA3,Van,NOPE,10,2026-01-01\n"), false), Ct);
        var good = await import.Handle(new ImportAssetsCommand("HQ", File("A1,Van,VEH,10,2026-01-01\nA2,Van,VEH,10,2026-01-01\nA3,Van,VEH,10,2026-01-01\n"), false), Ct);

        (preview.Value.Added, preview.Value.Saved).ShouldBe((1, false));
        (bad.Value.Saved, bad.Value.Problems.Count).ShouldBe((false, 1));
        (good.Value.Added, good.Value.Saved).ShouldBe((2, true));
        good.Value.Skipped.ToArray().ShouldBe(["A1"]);
        (await database.For("reg7").Assets.CountAsync(Ct)).ShouldBe(3);
    }
}
