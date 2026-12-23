using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Disposals;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class DisposalTests
{
    // 60,000 over 60 months = 1,000 a month, in service from 2026-03, nothing left at the end.
    private static Asset Van() =>
        Asset.Create("HQ", "A1", new("Van", null, "VEH", 60_000m, 0m, new DateOnly(2026, 3, 15), new(DepreciationMethod.StraightLine, 60, 0), null, null, null));

    [Fact]
    public void ASaleAfterTheLatestRunCatchesUpTheMonthsNotRunAndWorksOutTheGain()
    {
        // runs cover up to 2027-02 (12 months, 12,000); sold in 2027-04 for 50,000: catch-up March and April = 2,000.
        var f = Disposal.Figures(Van(), new DateOnly(2027, 4, 20), 50_000m, (2027, 2));

        (f.Accumulated, f.CatchUp, f.BookValue, f.GainOrLoss).ShouldBe((14_000m, 2_000m, 46_000m, 4_000m));
    }

    [Fact]
    public void ASaleBelowBookValueIsALossAndAScrapIsTheWholeBookValue()
    {
        var sold = Disposal.Figures(Van(), new DateOnly(2027, 2, 1), 30_000m, (2027, 2));
        var scrapped = Disposal.Figures(Van(), new DateOnly(2027, 2, 1), 0m, (2027, 2));

        (sold.CatchUp, sold.BookValue, sold.GainOrLoss).ShouldBe((0m, 48_000m, -18_000m));
        scrapped.GainOrLoss.ShouldBe(-48_000m);
    }

    [Fact]
    public void WithNoApprovedRunOnlyTheDisposalMonthIsCaughtUp()
    {
        var f = Disposal.Figures(Van(), new DateOnly(2027, 4, 20), 0m, null);

        (f.CatchUp, f.Accumulated).ShouldBe((1_000m, 14_000m));
    }

    [Fact]
    public void ADisposalCannotBeBeforeInServiceOrBeforeAMonthARunCoversOrOfADisposedAsset()
    {
        Should.Throw<DomainException>(() => Disposal.Figures(Van(), new DateOnly(2026, 3, 1), 0m, null));
        Should.Throw<DomainException>(() => Disposal.Figures(Van(), new DateOnly(2027, 1, 31), 0m, (2027, 2)));
        var van = Van();
        van.Dispose();
        Should.Throw<DomainException>(() => Disposal.Figures(van, new DateOnly(2027, 4, 1), 0m, null));
        Should.Throw<DomainException>(() => Disposal.Figures(Van(), new DateOnly(2027, 4, 1), -5m, null));
    }

    private static AssetDisposal Disposed(decimal proceeds, DisposalKind kind = DisposalKind.Sale)
    {
        var asset = Van();
        var figures = Disposal.Figures(asset, new DateOnly(2027, 4, 20), proceeds, (2027, 2));
        return AssetDisposal.Create(asset, kind, new DateOnly(2027, 4, 20), figures, "EGP", null);
    }

    [Theory]
    [InlineData(50_000)]
    [InlineData(30_000)]
    [InlineData(46_000)]
    [InlineData(0)]
    public void TheRequestBalancesWhateverTheOutcomeGivenEachRolesSide(int proceeds)
    {
        // Sides as the accountant's rules give them: debit-side roles add to debit when positive; credit-side roles add to credit when positive.
        var debitSide = new[] { "depreciation-expense", "asset-cost", "disposal-proceeds", "loss-on-disposal" };
        var lines = DisposalRequests.Lines(Disposed(proceeds));

        var debit = lines.Sum(l => debitSide.Contains(l.Role) ? l.Amount : -l.Amount);

        debit.ShouldBe(0m);
        lines.ShouldAllBe(l => l.Amount != 0 && l.CostCentre == "VEH");
    }

    [Fact]
    public void ASaleAtAGainBooksProceedsAndGainAndTakesBackCostAndAllDepreciation()
    {
        var lines = DisposalRequests.Lines(Disposed(50_000m));

        lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe(
        [
            ("depreciation-expense", 2_000m), ("accumulated-depreciation", 2_000m), ("accumulated-depreciation", -14_000m),
            ("asset-cost", -60_000m), ("disposal-proceeds", 50_000m), ("gain-on-disposal", 4_000m)
        ]);
    }

    [Fact]
    public void AScrapHasNoProceedsAndRefusesAny()
    {
        var asset = Van();
        var figures = Disposal.Figures(asset, new DateOnly(2027, 4, 20), 100m, (2027, 2));

        Should.Throw<DomainException>(() => AssetDisposal.Create(asset, DisposalKind.Scrap, new DateOnly(2027, 4, 20), figures, "EGP", null));
        DisposalRequests.Lines(Disposed(0m, DisposalKind.Scrap)).ShouldContain(l => l.Role == "loss-on-disposal" && l.Amount == 46_000m);
    }

    [Fact]
    public void ARefusedDisposalIsSentAgainAndAnOlderAnswerIsIgnored()
    {
        var d = Disposed(50_000m);
        var first = d.SendToLedger();
        Should.Throw<DomainException>(() => d.SendToLedger());

        d.LedgerRefused(first, "period-closed", "closed").ShouldBeTrue();
        var second = d.SendToLedger();

        d.LedgerBooked(first, "JE-1").ShouldBeFalse();
        d.LedgerBooked(second, "JE-2").ShouldBeTrue();
        (d.LedgerStatus.ToString(), d.LedgerEntry, second).ShouldBe(("Posted", "JE-2", 2));
        Should.Throw<DomainException>(() => d.SendToLedger());
    }
}
