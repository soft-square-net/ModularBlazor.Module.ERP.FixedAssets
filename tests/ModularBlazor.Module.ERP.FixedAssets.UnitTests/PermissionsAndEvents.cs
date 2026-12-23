using ModularBlazor.Module.ERP.FixedAssets.UseCases;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        FixedAssetsPermissions.All.Select(p => p.Name).OrderBy(n => n).ShouldBe(["erp-fixedassets.assets.read", "erp-fixedassets.assets.write", "erp-fixedassets.classes.write", "erp-fixedassets.export", "erp-fixedassets.read"]);
    }

    [Fact]
    public void OnlyTheCompanyEventIsReadSoFar() =>
        FixedAssetsEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1"]);
}
