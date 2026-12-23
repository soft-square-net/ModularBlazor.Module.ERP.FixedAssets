using ModularBlazor.Module.ERP.FixedAssets.Admin.Pages;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

public sealed class ReportPagesTests : FixedAssetsTestContext
{
    [Fact]
    public void TheReportsPageShowsTheRegisterByClassAndAssetWithTotalsAndTheDepreciationByMonth() => InCulture("en", () =>
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => page.Find("#rp-register"));

        page.Find("#rp-register-classes tr[data-class=VEH]").TextContent.ShouldContain("47,000.00");
        page.Find("#rp-register-book").TextContent.ShouldBe("47,000.00");
        page.Find("#rp-register tr[data-number=A1]").TextContent.ShouldContain("13,000.00");
        page.Find("#rp-depreciation-total").TextContent.ShouldBe("1,000.00");
        page.Find("#rp-depreciation tr[data-month='2']").ClassList.ShouldContain("rp-inactive");
        Api.Calls.ShouldContain(c => c.Path == "/api/erp-fixedassets/reports/HQ/register");
    });

    [Fact]
    public void ExportingTheRegisterAsksTheServerAndOffersTheFileAsADownloadLink() => InCulture("en", () =>
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => page.Find("#rp-register"));

        page.FindAll(".rp-export-button")[0].Click();

        page.WaitForAssertion(() => page.Find(".rp-download").GetAttribute("download").ShouldBe("asset-register-HQ-2027-03.xlsx"));
        page.Find(".rp-download").GetAttribute("href")!.ShouldStartWith("data:application/vnd.openxmlformats-officedocument.spreadsheetml.sheet;base64,UEsDBA==");
    });

    [Fact]
    public void EveryTextTheReportsAskForHasAnArabicTranslation()
    {
        var resource = typeof(Reports).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("ar.json", StringComparison.Ordinal)).ShouldHaveSingleItem();
        var ar = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Reports).Assembly.GetManifestResourceStream(resource)!)!;
        foreach (var file in new[] { "Reports.razor", "ExportButton.razor" })
            foreach (var key in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)), "L\\[\"(.*?)\"[,\\]]").Select(m => m.Groups[1].Value).Distinct())
            {
                ar.ShouldContainKey(key);
                ar[key].ShouldNotBe(key);
            }
    }
}
