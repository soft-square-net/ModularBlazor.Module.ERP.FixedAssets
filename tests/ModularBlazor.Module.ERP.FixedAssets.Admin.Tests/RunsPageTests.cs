using Bunit;
using ModularBlazor.Module.ERP.FixedAssets.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

public sealed class RunsPageTests : FixedAssetsTestContext
{
    private IRenderedComponent<Runs> Render()
    {
        var page = Render<Runs>();
        page.WaitForAssertion(() => page.Find("#rp-runs"));
        return page;
    }

    private IRenderedComponent<Runs> RenderOpened()
    {
        var page = Render();
        page.Find(".rp-run-open").Click();
        page.WaitForAssertion(() => page.Find("#rp-run-card"));
        return page;
    }

    [Fact]
    public void TheRunsOfTheCompanyAreListedWithTheirStatusAndTotal() => InCulture("en", () =>
    {
        var row = Render().Find("#rp-runs tr[data-month='2027-03']").TextContent;

        row.ShouldContain("Calculated");
        row.ShouldContain("2,000.00");
    });

    [Fact]
    public void AnOpenedRunShowsItsTotalsPerClassAndOffersCalculateApproveAndDiscard() => InCulture("en", () =>
    {
        var page = RenderOpened();

        page.Find("#rp-run-classes tr[data-class=VEH]").TextContent.ShouldContain("1,000.00");
        page.Find("#rp-run-total").TextContent.ShouldBe("2,000.00");
        page.FindAll("#rp-run-calculate, #rp-run-approve, #rp-run-delete").Count.ShouldBe(3);
        page.FindAll("#rp-run-post").Count.ShouldBe(0);
        page.Find("#rp-run-second").TextContent.ShouldContain("Someone other than");
        page.FindComponent<MudTailDataTable>().ShouldNotBeNull();
    });

    [Fact]
    public void ApprovingSendsTheRunsVersionAndThenOffersSendToFinance() => InCulture("en", () =>
    {
        var page = RenderOpened();

        page.Find("#rp-run-approve").Click();

        page.WaitForAssertion(() => page.Find("#rp-run-status").TextContent.ShouldBe("Approved"));
        Api.Bodies.ShouldContain(b => b.Path == "/api/erp-fixedassets/runs/HQ/2027/3/approve" && b.Body.Contains("\"version\":1"));
        page.FindAll("#rp-run-post").Count.ShouldBe(1);
        page.FindAll("#rp-run-approve").Count.ShouldBe(0);
    });

    [Fact]
    public void StartingARunPostsTheMonth() => InCulture("en", () =>
    {
        var page = Render();
        page.Find("#rp-run-year").Change("2027");
        page.Find("#rp-run-month").Change("3");

        page.Find("#rp-run-new-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-fixedassets/runs/HQ/2027/3")));
        page.WaitForAssertion(() => page.Find("#rp-run-status").TextContent.ShouldBe("Draft"));
    });

    [Fact]
    public void InArabicTheStatusAndTheButtonsAreTranslated() => InCulture("ar", () =>
    {
        var page = RenderOpened();

        page.Find("#rp-run-status").TextContent.ShouldBe("محسوبة");
        page.Find("#rp-run-approve").TextContent.ShouldBe("اعتماد وقفل");
    });

    [Fact]
    public void EveryTextTheScreenAsksForHasAnArabicTranslation()
    {
        var resource = typeof(Runs).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("ar.json", StringComparison.Ordinal)).ShouldHaveSingleItem();
        var ar = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Runs).Assembly.GetManifestResourceStream(resource)!)!;
        var en = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(typeof(Runs).Assembly.GetManifestResourceStream(resource.Replace("ar.json", "en.json"))!)!;
        var razor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Runs.razor"));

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
