namespace ModularBlazor.Module.ERP.FixedAssets.UseCases;

/// <summary>Module settings (section <c>FixedAssets</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class FixedAssetsOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has no copy of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";
}
