using System.Text;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Assets;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

/// <summary>The rules of asset classes and assets, and the Excel import, with no database.</summary>
public sealed class AssetRules
{
    private static readonly DepreciationTerms Straight = new(DepreciationMethod.StraightLine, 60, 0);

    private static AssetDetails Details(decimal cost = 100_000m, decimal residual = 10_000m, DepreciationTerms? terms = null, DateOnly? date = null) =>
        new("Delivery van", "سيارة توصيل", "veh", cost, residual, date ?? new(2026, 3, 1), terms ?? Straight, " Cairo store ", null, null);

    [Fact]
    public void AClassKeepsItsTermsAndAStraightLineClassHasNoRate()
    {
        var item = AssetClass.Create("hq", "veh", new("Vehicles", null, DepreciationMethod.StraightLine, 60, 25m));

        (item.Code, item.CompanyCode, item.NameAr, item.RatePercent, item.LifeMonths, item.IsActive).ShouldBe(("VEH", "HQ", "Vehicles", 0m, 60, true));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1201, 0)]
    public void ALifeOutsideOneToTwelveHundredMonthsIsRefused(int months, decimal rate) =>
        Should.Throw<DomainException>(() => AssetClass.Create("HQ", "X", new("X", null, DepreciationMethod.StraightLine, months, rate)));

    [Theory]
    [InlineData(0)]
    [InlineData(100.5)]
    [InlineData(10.123)]
    public void ADecliningBalanceClassNeedsAYearlyRateAboveZeroUpToOneHundred(decimal rate) =>
        Should.Throw<DomainException>(() => AssetClass.Create("HQ", "X", new("X", null, DepreciationMethod.DecliningBalance, 60, rate)));

    [Fact]
    public void ChangingAClassRaisesItsVersionAndCanDeactivateIt()
    {
        var item = AssetClass.Create("HQ", "VEH", new("Vehicles", "مركبات", DepreciationMethod.DecliningBalance, 60, 20m));

        item.Update(new("Cars", "سيارات", DepreciationMethod.StraightLine, 48, 0), false);

        (item.Version, item.IsActive, item.NameEn, item.LifeMonths, item.RatePercent).ShouldBe((1, false, "Cars", 48, 0m));
    }

    [Fact]
    public void AnAssetIsRegisteredActiveWithItsNumberUpperCaseAndTrimmedText()
    {
        var asset = Asset.Create("hq", "a-001", Details());

        (asset.Number, asset.Status, asset.Location, asset.Cost, asset.ResidualValue).ShouldBe(("A-001", AssetStatus.Active, "Cairo store", 100_000m, 10_000m));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(100, 101)]
    [InlineData(100, -1)]
    [InlineData(100.005, 0)]
    public void ACostBelowOneOrAResidualAboveTheCostOrTooManyDecimalsIsRefused(double cost, double residual) =>
        Should.Throw<DomainException>(() => Asset.Create("HQ", "A1", Details((decimal)cost, (decimal)residual)));

    [Fact]
    public void AnInServiceDateOutOfRangeIsRefused() =>
        Should.Throw<DomainException>(() => Asset.Create("HQ", "A1", Details(date: new(1950, 1, 1))));

    [Fact]
    public void AnAssetKeepsItsOwnTermsWhateverItsClassSaysLater()
    {
        var cls = AssetClass.Create("HQ", "VEH", new("Vehicles", null, DepreciationMethod.StraightLine, 60, 0));
        var asset = Asset.Create("HQ", "A1", Details(terms: cls.Terms));

        cls.Update(new("Vehicles", null, DepreciationMethod.StraightLine, 36, 0), true);

        asset.LifeMonths.ShouldBe(60);
    }

    [Fact]
    public void ADisposedAssetCannotBeChanged()
    {
        var asset = Asset.Create("HQ", "A1", Details());
        typeof(Asset).GetProperty(nameof(Asset.Status))!.SetValue(asset, AssetStatus.Disposed);

        Should.Throw<DomainException>(() => asset.Update(Details(cost: 5m, residual: 0)));
    }

    private static (List<Asset> Assets, List<string> Skipped, List<ImportProblem> Problems) Import(string csv, params string[] existing)
    {
        var classes = new Dictionary<string, AssetClass>
        {
            ["VEH"] = AssetClass.Create("HQ", "VEH", new("Vehicles", null, DepreciationMethod.StraightLine, 60, 0)),
            ["OLD"] = AssetClass.Create("HQ", "OLD", new("Old", null, DepreciationMethod.StraightLine, 12, 0))
        };
        classes["OLD"].Update(new("Old", null, DepreciationMethod.StraightLine, 12, 0), false);
        return AssetImport.Build("HQ", SheetReader.Read(Encoding.UTF8.GetBytes(csv)), existing.ToHashSet(), classes);
    }

    [Fact]
    public void ImportTakesTheTermsOfTheClassAndSkipsNumbersAlreadyInTheRegister()
    {
        var (assets, skipped, problems) = Import("Number,Name (English),Class,Cost,Residual value,In service,Location\nA1,Van,veh,\"100,000\",10000,2026-03-01,Cairo\nA2,Truck,VEH,50000,,2026/04/01,\n", "A2");

        problems.ShouldBeEmpty();
        skipped.ShouldBe(["A2"]);
        var a = assets.ShouldHaveSingleItem();
        (a.Number, a.Cost, a.ResidualValue, a.InServiceDate, a.LifeMonths, a.Location).ShouldBe(("A1", 100_000m, 10_000m, new DateOnly(2026, 3, 1), 60, "Cairo"));
    }

    [Fact]
    public void ImportAcceptsAnExcelDateNumber()
    {
        var (assets, _, problems) = Import("Number,Name,Class,Cost,In service\nA1,Van,VEH,1000,46082\n");

        problems.ShouldBeEmpty();
        assets.Single().InServiceDate.ShouldBe(new DateOnly(2026, 3, 1));
    }

    [Fact]
    public void ImportNamesEveryProblemAndSavesNothingFromTheBadRows()
    {
        var (assets, _, problems) = Import("Number,Name,Class,Cost,In service\nA1,Van,NOPE,1000,2026-03-01\nA2,Van,OLD,1000,2026-03-01\nA3,Van,VEH,abc,2026-03-01\nA4,Van,VEH,1000,soon\nA5,Van,VEH,0,2026-03-01\nA6,Van,VEH,1000,2026-03-01\nA6,Van,VEH,1000,2026-03-01\n");

        problems.Select(p => p.Row).ShouldBe([2, 3, 4, 5, 6, 8]);
        assets.Count.ShouldBe(1);
    }

    [Fact]
    public void ImportNeedsTheNumberClassCostAndDateColumns() =>
        Import("Number,Name,Cost\nA1,Van,10\n").Problems.ShouldHaveSingleItem().Row.ShouldBe(1);

    [Fact]
    public void TheSearchSpecMatchesNumberAndEitherName()
    {
        var spec = new AssetsOfCompanySpec("HQ", "van", AssetStatus.Active);
        var assets = new[]
        {
            Asset.Create("HQ", "A1", Details()),
            Asset.Create("HQ", "A2", Details() with { NameEn = "Desk", NameAr = "مكتب" }),
            Asset.Create("OTHER", "A3", Details())
        };

        spec.Evaluate(assets).Select(a => a.Number).ShouldBe(["A1"]);
    }
}
