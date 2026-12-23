namespace ModularBlazor.Module.ERP.FixedAssets.UseCases;

/// <summary>The events this module reads. It publishes the posting request of a depreciation run.</summary>
public static class FixedAssetsEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>What this module asks Finance to book: depreciation totals per class, never an asset's own figures.</summary>
    public const string PostingRequested = "erp-fixedassets.posting-requested.v1";

    /// <summary>A depreciation run Finance booked: totals per class for reports, never an asset's own figures. <c>Version</c> is the send number, so a later send replaces an earlier one.</summary>
    public const string DepreciationPosted = "erp-fixedassets.depreciation-posted.v1";

    /// <summary>Finance's answers to this module's posting requests; the module's id is on the document of each.</summary>
    public const string EntryPosted = "erp-finance.entry-posted.v1";
    public const string PostingRejected = "erp-finance.posting-rejected.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, EntryPosted, PostingRejected];
}
