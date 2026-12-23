using Ardalis.Specification;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class DashboardQuery
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private static GetDashboardHandler Handler(CompanyCopy? known, CompanyInfo? atMasterData = null)
    {
        var copies = Substitute.For<IRepository<CompanyCopy>>();
        copies.FirstOrDefaultAsync(Arg.Any<ISpecification<CompanyCopy>>(), Arg.Any<CancellationToken>()).Returns(known);
        var lookup = Substitute.For<ICompanyLookup>();
        lookup.FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(atMasterData);
        var assets = Substitute.For<IReadRepository<Asset>>();
        assets.ListAsync(Arg.Any<ISpecification<Asset>>(), Arg.Any<CancellationToken>()).Returns([]);
        return new GetDashboardHandler(new CompanyDirectory(copies, lookup), assets, Substitute.For<IReadRepository<AssetDisposal>>(), Substitute.For<IReadRepository<DepreciationRun>>(), new Clock());
    }

    [Fact]
    public async Task AKnownCompanyWithNoAssetsGivesItsHeaderAndNoTiles()
    {
        var result = await Handler(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1)).Handle(new GetDashboardQuery("hq"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.CompanyCode, result.Value.NameEn, result.Value.BaseCurrency, result.Value.Tiles.Count).ShouldBe(("HQ", "Nile Press", "EGP", 0));
        result.Value.GeneratedAt.ShouldBe(new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task AnUnknownCompanyIsNotFound()
    {
        var result = await Handler(null).Handle(new GetDashboardQuery("NOPE"), CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
