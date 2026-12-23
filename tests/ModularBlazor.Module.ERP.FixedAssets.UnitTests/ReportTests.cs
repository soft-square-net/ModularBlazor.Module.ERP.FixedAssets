using System.IO.Compression;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Reports;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class ReportTests
{
    private static readonly DateTimeOffset Now = new(2027, 4, 5, 9, 0, 0, TimeSpan.Zero);

    private static Asset AssetOf(string number, decimal cost, int months, DateOnly inService, string cls = "VEH") =>
        Asset.Create("HQ", number, new("Asset " + number, "أصل " + number, cls, cost, 0m, inService, new(DepreciationMethod.StraightLine, months, 0), "Cairo", null, null));

    private static readonly Asset[] Assets =
    [
        AssetOf("A1", 60_000m, 60, new(2026, 3, 1)),          // 1,000 a month
        AssetOf("A2", 24_000m, 24, new(2027, 1, 1), "IT"),    // 1,000 a month
        AssetOf("A3", 12_000m, 12, new(2027, 6, 1)),          // not yet in service in March
        AssetOf("A4", 12_000m, 12, new(2026, 1, 1))           // sold in February
    ];

    private static AssetDisposal SoldIn(Asset a, DateOnly date)
    {
        var figures = Disposal.Figures(a, date, 1_000m, null);
        return AssetDisposal.Create(a, DisposalKind.Sale, date, figures, "EGP", null);
    }

    [Fact]
    public void TheRegisterAtAMonthEndHasAssetsInServiceAndNotYetDisposedWithTheirBookValue()
    {
        var register = Reports.Register("HQ", "EGP", Assets, [SoldIn(Assets[3], new DateOnly(2027, 2, 10))], 2027, 3);

        register.Rows.Select(r => r.Number).ToArray().ShouldBe(["A1", "A2"]);
        register.Rows[0].Accumulated.ShouldBe(13_000m);    // March 2026 .. March 2027 = 13 months
        register.Rows[1].BookValue.ShouldBe(21_000m);
        register.Classes.Select(c => (c.ClassCode, c.Assets, c.BookValue)).ToArray().ShouldBe([("IT", 1, 21_000m), ("VEH", 1, 47_000m)]);
        (register.Cost, register.Accumulated, register.BookValue).ShouldBe((84_000m, 16_000m, 68_000m));
    }

    [Fact]
    public void AnAssetDisposedAfterTheMonthIsStillInTheRegisterOfThatMonth()
    {
        var register = Reports.Register("HQ", "EGP", Assets, [SoldIn(Assets[3], new DateOnly(2027, 2, 10))], 2027, 1);

        register.Rows.Select(r => r.Number).ToArray().ShouldBe(["A1", "A2", "A4"]);
    }

    private static DepreciationRun Run(int month, RunStatus status)
    {
        var run = DepreciationRun.Open("HQ", 2027, month, "EGP");
        run.Calculate(Assets.Where(a => a.Number is "A1" or "A2"), "ann", Now);
        if (status != RunStatus.Calculated) run.Approve("bob", Now);
        return run;
    }

    [Fact]
    public void TheDepreciationReportCountsOnlyApprovedRunsOfTheYearPerClassAndMonth()
    {
        var report = Reports.DepreciationByMonth("HQ", "EGP", [Run(1, RunStatus.Approved), Run(2, RunStatus.Approved), Run(3, RunStatus.Calculated)], 2027);

        report.Classes.ToArray().ShouldBe(["IT", "VEH"]);
        report.Months.Count.ShouldBe(12);
        (report.Months[0].Run, report.Months[0].Total).ShouldBe((true, 2_000m));
        (report.Months[2].Run, report.Months[2].Total).ShouldBe((false, 0m));
        report.ClassTotals.ToArray().ShouldBe([2_000m, 2_000m]);
        report.Total.ShouldBe(4_000m);
    }

    [Fact]
    public void TheWorkbookIsAValidXlsxWithTheReportsSheetsInArabicAndEnglish()
    {
        var register = Reports.Register("HQ", "EGP", Assets, [], 2027, 3);

        foreach (var arabic in new[] { false, true })
        {
            var bytes = WorkbookWriter.Write(Reports.RegisterSheets(register, arabic), arabic);
            using var zip = new ZipArchive(new MemoryStream(bytes));
            zip.Entries.Select(e => e.FullName).ShouldContain("xl/worksheets/sheet2.xml");
            using var sheet = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = sheet.ReadToEnd();
            xml.ShouldContain("13000");
            xml.ShouldContain(arabic ? "سجل الأصول" : "Asset register");
        }
    }
}
