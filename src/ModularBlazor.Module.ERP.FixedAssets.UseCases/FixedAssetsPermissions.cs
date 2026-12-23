namespace ModularBlazor.Module.ERP.FixedAssets.UseCases;

public static class FixedAssetsPermissions
{
    public const string Read = "erp-fixedassets.read";

    /// <summary>Declared from FA0 so grants can be given early; nothing uses it until FA4.</summary>
    public const string Export = "erp-fixedassets.export";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the asset register and its reports for the companies the user may see"),
        new(Export, "Download the register and reports as Excel files (nothing offers it before FA4)")
    ];
}
