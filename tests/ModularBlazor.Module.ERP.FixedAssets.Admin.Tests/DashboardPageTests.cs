using ModularBlazor.Module.ERP.FixedAssets.Admin.Pages;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

public sealed class DashboardPageTests : FixedAssetsTestContext
{
    private IRenderedComponent<Dashboard> Render()
    {
        var page = Render<Dashboard>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-fixedassets/dashboard/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-company-card"));
        return page;
    }

    [Fact]
    public void InEnglishItShowsTheCompanyAndTheEmptyState() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-company-name").TextContent.ShouldBe("Nile Press");
        page.Find("#rp-company-code").TextContent.ShouldBe("HQ");
        page.Find("#rp-currency").TextContent.ShouldBe("EGP");
        page.Find("#rp-generated").TextContent.ShouldBe("2027-03-15 09:00 UTC");
        page.Find("#rp-empty").TextContent.ShouldContain("No assets yet");
        page.FindAll("#rp-tiles").Count.ShouldBe(0);
    });

    [Fact]
    public void InArabicItShowsTheArabicNameAndTheTranslatedEmptyState() => InCulture("ar", () =>
    {
        var page = Render();

        page.Find("#rp-company-name").TextContent.ShouldBe("دار النيل");
        page.Find("#rp-empty").TextContent.ShouldContain("لا توجد أصول بعد");
        page.Markup.ShouldNotContain("No assets yet");
    });

    [Fact]
    public void TheCompanyPickerListsTheCompaniesOfMasterData()
    {
        var page = Render();

        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
    }

    [Fact]
    public void EveryTextTheScreenAsksForHasAnArabicTranslation()
    {
        var resource = typeof(Dashboard).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("ar.json", StringComparison.Ordinal)).ShouldHaveSingleItem();
        var ar = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Dashboard).Assembly.GetManifestResourceStream(resource)!)!;
        var en = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Dashboard).Assembly.GetManifestResourceStream(resource.Replace("ar.json", "en.json"))!)!;
        var razor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dashboard.razor"));

        var keys = System.Text.RegularExpressions.Regex.Matches(razor, "L\\[\"(.*?)\"\\]").Select(m => m.Groups[1].Value).Distinct().ToList();

        keys.ShouldNotBeEmpty();
        foreach (var key in keys)
        {
            ar.ShouldContainKey(key);
            en.ShouldContainKey(key);
            ar[key].ShouldNotBe(key);
        }
    }
}
