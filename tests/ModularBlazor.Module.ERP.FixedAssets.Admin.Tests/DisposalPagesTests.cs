using ModularBlazor.Module.ERP.FixedAssets.Admin.Pages;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

public sealed class DisposalPagesTests : FixedAssetsTestContext
{
    [Fact]
    public void TheDisposalsPageListsWhatEachCameToAndOffersToSendARefusedOneAgain() => InCulture("en", () =>
    {
        var page = Render<Disposals>();
        page.WaitForAssertion(() => page.Find("#rp-disposals"));

        var row = page.Find("#rp-disposals tr[data-number=A1]").TextContent;
        row.ShouldContain("46,000.00");
        row.ShouldContain("4,000.00");
        row.ShouldContain("Refused: No rule for asset-cost.");
        page.FindAll(".rp-d-resend").Count.ShouldBe(1);

        page.Find(".rp-d-resend").Click();
        page.WaitForAssertion(() => Api.Bodies.ShouldContain(b => b.Path == "/api/erp-fixedassets/disposals/HQ/A1/post" && b.Body.Contains("\"version\":2")));
    });

    [Fact]
    public void ADisposalNeedsItsFiguresShownBeforeItCanBeSavedAndThenPostsTheAssetsVersion() => InCulture("en", () =>
    {
        var page = Render<Assets>();
        page.WaitForAssertion(() => page.Find("#rp-assets"));
        page.Find(".rp-a-dispose").Click();
        page.WaitForAssertion(() => page.Find("#rp-d-form"));
        page.Find("#rp-d-save").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#rp-d-date").Change("2027-04-20");
        page.Find("#rp-d-proceeds").Change("50000");

        page.Find("#rp-d-preview").Click();
        page.WaitForAssertion(() => page.Find("#rp-d-figures"));
        page.Find("#rp-d-gain").TextContent.ShouldBe("4,000.00");
        page.Find("#rp-d-figures").TextContent.ShouldContain("Gain");
        page.Find("#rp-d-save").HasAttribute("disabled").ShouldBeFalse();
        page.Find("#rp-d-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContain(b => b.Method == "POST" && b.Path == "/api/erp-fixedassets/disposals/HQ/A1"));
        var body = Api.Bodies.Single(b => b.Path == "/api/erp-fixedassets/disposals/HQ/A1").Body;
        body.ShouldContain("\"version\":0");
        body.ShouldContain("\"date\":\"2027-04-20\"");
        body.ShouldContain("\"proceeds\":50000");
        body.ShouldContain("\"kind\":\"sale\"");
    });

    [Theory]
    [InlineData("Disposals.razor")]
    [InlineData("Assets.razor")]
    public void EveryTextTheScreenAsksForHasAnArabicTranslation(string file)
    {
        var resource = typeof(Disposals).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("ar.json", StringComparison.Ordinal)).ShouldHaveSingleItem();
        var ar = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Disposals).Assembly.GetManifestResourceStream(resource)!)!;
        var en = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Disposals).Assembly.GetManifestResourceStream(resource.Replace("ar.json", "en.json"))!)!;
        var razor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

        foreach (var key in System.Text.RegularExpressions.Regex.Matches(razor, "L\\[\"(.*?)\"[,\\]]").Select(m => m.Groups[1].Value).Distinct())
        {
            ar.ShouldContainKey(key);
            en.ShouldContainKey(key);
            ar[key].ShouldNotBe(key);
        }
    }
}
