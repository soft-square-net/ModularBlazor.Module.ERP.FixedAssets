using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Runs;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

/// <summary>The monthly amounts, and the run's life from calculation to Finance, with no database.</summary>
public sealed class DepreciationTests
{
    private static readonly DateTimeOffset Now = new(2027, 4, 5, 9, 0, 0, TimeSpan.Zero);

    private static Asset AssetOf(string number, decimal cost, decimal residual, DepreciationTerms terms, DateOnly inService, string cls = "VEH") =>
        Asset.Create("HQ", number, new("Asset " + number, null, cls, cost, residual, inService, terms, null, null, null));

    private static DepreciationTerms Line(int months) => new(DepreciationMethod.StraightLine, months, 0);

    [Fact]
    public void StraightLineTakesTheSameAmountEveryMonthFromTheInServiceMonth()
    {
        var van = AssetOf("A1", 100_000m, 10_000m, Line(60), new(2026, 3, 20));

        Depreciation.ForMonth(van, 2026, 2).ShouldBe(0m);
        Depreciation.ForMonth(van, 2026, 3).ShouldBe(1_500m);
        Depreciation.ForMonth(van, 2027, 3).ShouldBe(1_500m);
        Depreciation.AccumulatedAt(van, 2026, 4).ShouldBe(3_000m);
    }

    [Fact]
    public void TheMonthsOfALifeAddUpExactlyToCostLessResidualAndThenStop()
    {
        var thing = AssetOf("A1", 1_000m, 0m, Line(7), new(2026, 1, 1));   // 142.857...

        var amounts = Enumerable.Range(0, 12).Select(i => Depreciation.ForMonth(thing, 2026 + (i / 12), 1 + i % 12)).ToList();

        amounts.Sum().ShouldBe(1_000m);
        amounts.Skip(7).ShouldAllBe(a => a == 0m);
        amounts.Take(7).ShouldAllBe(a => a >= 142.85m && a <= 142.87m);
    }

    [Fact]
    public void DecliningBalanceTakesAMonthlyShareOfTheYearlyRateOfTheBookValueNeverBelowResidual()
    {
        var pc = AssetOf("A1", 12_000m, 2_000m, new(DepreciationMethod.DecliningBalance, 120, 24m), new(2026, 1, 1));   // 2% a month

        Depreciation.ForMonth(pc, 2026, 1).ShouldBe(240m);
        Depreciation.ForMonth(pc, 2026, 2).ShouldBe(235.20m);
        var late = AssetOf("A2", 12_000m, 11_990m, new(DepreciationMethod.DecliningBalance, 120, 24m), new(2026, 1, 1));
        Depreciation.AccumulatedAt(late, 2027, 12).ShouldBe(10m);
    }

    [Fact]
    public void AtTheEndOfItsLifeADecliningBalanceAssetIsDownToResidual()
    {
        var pc = AssetOf("A1", 12_000m, 2_000m, new(DepreciationMethod.DecliningBalance, 12, 24m), new(2026, 1, 1));

        Depreciation.AccumulatedAt(pc, 2026, 12).ShouldBe(10_000m);
        Depreciation.ForMonth(pc, 2027, 1).ShouldBe(0m);
    }

    [Fact]
    public void AnAssetWithNothingToDepreciateLosesNothing() =>
        Depreciation.ForMonth(AssetOf("A1", 500m, 500m, Line(12), new(2026, 1, 1)), 2026, 6).ShouldBe(0m);

    [Fact]
    public void ARunHasALinePerAssetThatLosesValueAndTotalsPerClass()
    {
        var run = DepreciationRun.Open("hq", 2027, 3, "EGP");
        var assets = new[]
        {
            AssetOf("A1", 60_000m, 0m, Line(60), new(2026, 3, 1)),
            AssetOf("A2", 24_000m, 0m, Line(24), new(2027, 1, 1), "IT"),
            AssetOf("A3", 12_000m, 0m, Line(12), new(2027, 4, 1)),   // not yet in service
            AssetOf("A4", 6_000m, 0m, Line(12), new(2020, 1, 1))     // life over
        };

        run.Calculate(assets, "sam", Now);

        run.Lines.Select(l => l.AssetNumber).ToArray().ShouldBe(["A1", "A2"]);
        run.ClassTotals.Select(c => (c.ClassCode, c.Amount)).ToArray().ShouldBe([("IT", 1_000m), ("VEH", 1_000m)]);
        (run.Total, run.Status, run.CalculatedBy).ShouldBe((2_000m, RunStatus.Calculated, "sam"));
    }

    [Fact]
    public void CalculatingAgainReplacesTheLinesAndALockedRunCannotBeCalculated()
    {
        var run = DepreciationRun.Open("HQ", 2027, 3, "EGP");
        run.Calculate([AssetOf("A1", 60_000m, 0m, Line(60), new(2026, 3, 1))], "sam", Now);
        run.Calculate([AssetOf("A2", 120_000m, 0m, Line(60), new(2026, 3, 1))], "sam", Now);
        run.Lines.Single().Amount.ShouldBe(2_000m);

        run.Approve("kim", Now);

        Should.Throw<DomainException>(() => run.Calculate([], "sam", Now));
    }

    [Fact]
    public void TheCalculatorCannotApproveAndAnEmptyRunCannotBeApproved()
    {
        var run = DepreciationRun.Open("HQ", 2027, 3, "EGP");
        Should.Throw<DomainException>(() => run.Approve("kim", Now));      // not calculated
        run.Calculate([], "sam", Now);
        Should.Throw<DomainException>(() => run.Approve("kim", Now));      // nothing to approve
        run.Calculate([AssetOf("A1", 60_000m, 0m, Line(60), new(2026, 3, 1))], "sam", Now);
        Should.Throw<DomainException>(() => run.Approve("sam", Now));      // same person

        run.Approve("kim", Now);

        (run.Status, run.ApprovedBy).ShouldBe((RunStatus.Approved, "kim"));
    }

    [Fact]
    public void FinanceIsAskedForTwoLinesPerClassWithTheClassAsCostCentreOnTheMonthEnd()
    {
        var run = DepreciationRun.Open("HQ", 2027, 2, "EGP");
        run.Calculate([AssetOf("A1", 60_000m, 0m, Line(60), new(2026, 3, 1)), AssetOf("A2", 24_000m, 0m, Line(24), new(2027, 1, 1), "IT")], "sam", Now);

        var lines = LedgerRequests.Lines(run);

        lines.Select(l => (l.Role, l.Amount, l.CostCentre)).ToArray().ShouldBe(
        [
            ("depreciation-expense", 1_000m, "IT"), ("accumulated-depreciation", 1_000m, "IT"),
            ("depreciation-expense", 1_000m, "VEH"), ("accumulated-depreciation", 1_000m, "VEH")
        ]);
        LedgerRequests.DateOf(run).ShouldBe(new DateOnly(2027, 2, 28));
        LedgerRequests.IdOf(run).ShouldBe("HQ-2027-02");
    }

    [Fact]
    public void AnAnswerToAnOlderSendIsIgnoredAndARefusedRunCanBeSentAgain()
    {
        var run = DepreciationRun.Open("HQ", 2027, 3, "EGP");
        run.Calculate([AssetOf("A1", 60_000m, 0m, Line(60), new(2026, 3, 1))], "sam", Now);
        run.Approve("kim", Now);
        var first = run.SendToLedger();
        Should.Throw<DomainException>(() => run.SendToLedger());           // waiting for the answer

        run.LedgerRefused(first, "period-closed", "The period is closed.").ShouldBeTrue();
        var second = run.SendToLedger();
        run.LedgerBooked(first, "JE-1").ShouldBeFalse();
        run.LedgerBooked(second, "JE-2").ShouldBeTrue();

        (run.Status, run.LedgerStatus, run.LedgerEntry, second).ShouldBe((RunStatus.Posted, LedgerStatus.Posted, "JE-2", 2));
    }
}
