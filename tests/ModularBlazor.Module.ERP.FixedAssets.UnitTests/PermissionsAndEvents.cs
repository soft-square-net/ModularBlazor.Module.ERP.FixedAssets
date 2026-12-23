using ModularBlazor.Module.ERP.FixedAssets.UseCases;

namespace ModularBlazor.Module.ERP.FixedAssets.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreReadAndExportUnderThePrefix()
    {
        FixedAssetsPermissions.All.Select(p => p.Name).ShouldBe(["erp-fixedassets.read", "erp-fixedassets.export"]);
    }

    [Fact]
    public void OnlyTheCompanyEventIsReadSoFar() =>
        FixedAssetsEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1"]);
}
