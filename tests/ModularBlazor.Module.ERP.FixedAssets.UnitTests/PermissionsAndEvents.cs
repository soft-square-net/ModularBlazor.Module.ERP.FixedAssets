using ModularBlazor.Module.ERP.FixedAssets.UseCases;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        FixedAssetsPermissions.All.Select(p => p.Name).OrderBy(n => n).ShouldBe(["erp-fixedassets.assets.read", "erp-fixedassets.assets.write", "erp-fixedassets.classes.write", "erp-fixedassets.disposals.read", "erp-fixedassets.disposals.write", "erp-fixedassets.export", "erp-fixedassets.read", "erp-fixedassets.replay", "erp-fixedassets.runs.approve", "erp-fixedassets.runs.calculate", "erp-fixedassets.runs.post", "erp-fixedassets.runs.read"]);
    }

    [Fact]
    public void TheCompanyEventAndFinancesTwoAnswersAreRead() =>
        FixedAssetsEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-finance.entry-posted.v1", "erp-finance.posting-rejected.v1"]);
}
