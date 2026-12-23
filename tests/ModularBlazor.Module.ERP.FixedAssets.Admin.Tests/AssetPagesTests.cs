using ModularBlazor.Module.ERP.FixedAssets.Admin.Pages;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

public sealed class AssetPagesTests : FixedAssetsTestContext
{
    private IRenderedComponent<TPage> Render<TPage>(string table) where TPage : Microsoft.AspNetCore.Components.IComponent
    {
        var page = Render<TPage>();
        page.WaitForAssertion(() => page.Find(table));
        return page;
    }

    [Fact]
    public void TheRegisterListsTheAssetsOfTheCompanyAndAsksTheApiForAPage() => InCulture("en", () =>
    {
        var page = Render<Assets>("#rp-assets");

        var row = page.Find("#rp-assets tr[data-number=A1]");
        row.TextContent.ShouldContain("Delivery van");
        row.TextContent.ShouldContain("100,000.00");
        row.TextContent.ShouldContain("2026-03-01");
        page.Find("#rp-paging").TextContent.ShouldContain("1 assets, page 1 of 1");
        Api.Calls.ShouldContain(("GET", "/api/erp-fixedassets/assets/HQ"));
    });

    [Fact]
    public void InArabicTheRegisterShowsTheArabicNames() => InCulture("ar", () =>
    {
        var page = Render<Assets>("#rp-assets");

        page.Find("#rp-assets tr[data-number=A1]").TextContent.ShouldContain("سيارة توصيل");
        page.Markup.ShouldContain("الرقم");
    });

    [Fact]
    public void ChoosingAClassFillsTheTermsOfANewAsset() => InCulture("en", () =>
    {
        var page = Render<Assets>("#rp-assets");
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-a-form"));

        page.Find("#rp-a-class").Change("IT");

        page.Find("#rp-a-method").GetAttribute("value").ShouldBe("declining-balance");
        page.Find("#rp-a-life").GetAttribute("value").ShouldBe("36");
        page.Find("#rp-a-rate").GetAttribute("value").ShouldBe("30");
    });

    [Fact]
    public void SavingANewAssetPostsItsDetailsToTheApi() => InCulture("en", () =>
    {
        var page = Render<Assets>("#rp-assets");
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-a-form"));
        page.Find("#rp-a-number").Change("A2");
        page.Find("#rp-a-en").Change("Forklift");
        page.Find("#rp-a-class").Change("VEH");
        page.Find("#rp-a-cost").Change("2500.50");
        page.Find("#rp-a-date").Change("2026-04-15");

        page.Find("#rp-a-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContain(b => b.Method == "POST" && b.Path == "/api/erp-fixedassets/assets/HQ"));
        var body = Api.Bodies.Single(b => b.Path == "/api/erp-fixedassets/assets/HQ").Body;
        body.ShouldContain("\"number\":\"A2\"");
        body.ShouldContain("\"cost\":2500.50");
        body.ShouldContain("\"inServiceDate\":\"2026-04-15\"");
        body.ShouldContain("\"classCode\":\"VEH\"");
    });

    [Fact]
    public void TheClassesPageListsTheClassesWithTheirTerms() => InCulture("en", () =>
    {
        var page = Render<Classes>("#rp-classes");

        page.Find("#rp-classes tr[data-code=VEH]").TextContent.ShouldContain("Straight line");
        var it = page.Find("#rp-classes tr[data-code=IT]").TextContent;
        it.ShouldContain("Declining balance");
        it.ShouldContain("30%");
    });

    [Fact]
    public void ANewClassPostsToTheApiAndTheRateIsOnlyAskedForDecliningBalance() => InCulture("en", () =>
    {
        var page = Render<Classes>("#rp-classes");
        page.Find("#rp-c-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-c-form"));
        page.FindAll("#rp-c-rate").Count.ShouldBe(0);
        page.Find("#rp-c-code").Change("NEW");
        page.Find("#rp-c-method").Change("declining-balance");
        page.FindAll("#rp-c-rate").Count.ShouldBe(1);
        page.Find("#rp-c-rate").Change("25");

        page.Find("#rp-c-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContain(b => b.Method == "POST" && b.Path == "/api/erp-fixedassets/classes/HQ"));
        var body = Api.Bodies.Single(b => b.Path == "/api/erp-fixedassets/classes/HQ").Body;
        body.ShouldContain("\"code\":\"NEW\"");
        body.ShouldContain("\"method\":\"declining-balance\"");
        body.ShouldContain("\"ratePercent\":25");
    });

    [Theory]
    [InlineData("Assets.razor")]
    [InlineData("Classes.razor")]
    public void EveryTextTheScreenAsksForHasAnArabicTranslation(string file)
    {
        var resource = typeof(Assets).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("ar.json", StringComparison.Ordinal)).ShouldHaveSingleItem();
        var ar = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Assets).Assembly.GetManifestResourceStream(resource)!)!;
        var en = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Assets).Assembly.GetManifestResourceStream(resource.Replace("ar.json", "en.json"))!)!;
        var razor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

        var keys = System.Text.RegularExpressions.Regex.Matches(razor, "L\\[\"(.*?)\"[,\\]]").Select(m => m.Groups[1].Value).Distinct().ToList();

        keys.ShouldNotBeEmpty();
        foreach (var key in keys)
        {
            ar.ShouldContainKey(key);
            en.ShouldContainKey(key);
            ar[key].ShouldNotBe(key);
        }
    }
}
