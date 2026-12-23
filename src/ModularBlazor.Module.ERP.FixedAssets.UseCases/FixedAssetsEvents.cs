namespace ModularBlazor.Module.ERP.FixedAssets.UseCases;

/// <summary>The events this module reads. Slice FA2 adds the ones it publishes (posting requests to Finance).</summary>
public static class FixedAssetsEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged];
}
