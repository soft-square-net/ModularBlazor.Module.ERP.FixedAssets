namespace ModularBlazor.Module.ERP.FixedAssets.UseCases;

public static class FixedAssetsPermissions
{
    public const string Read = "erp-fixedassets.read";
    public const string ClassesWrite = "erp-fixedassets.classes.write";
    public const string AssetsRead = "erp-fixedassets.assets.read";
    public const string AssetsWrite = "erp-fixedassets.assets.write";

    public const string DisposalsRead = "erp-fixedassets.disposals.read";
    public const string DisposalsWrite = "erp-fixedassets.disposals.write";
    public const string RunRead = "erp-fixedassets.runs.read";
    public const string RunCalculate = "erp-fixedassets.runs.calculate";
    public const string RunApprove = "erp-fixedassets.runs.approve";
    public const string RunPost = "erp-fixedassets.runs.post";

    public const string Export = "erp-fixedassets.export";
    public const string Replay = "erp-fixedassets.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the asset dashboard of the companies the user may see"),
        new(AssetsRead, "View the asset register and the asset classes"),
        new(AssetsWrite, "Register, change and import assets"),
        new(ClassesWrite, "Add and change asset classes and their default depreciation terms"),
        new(DisposalsRead, "View disposed assets and what they came to"),
        new(DisposalsWrite, "Sell or scrap an asset and send its entry to Finance"),
        new(RunRead, "View the monthly depreciation runs"),
        new(RunCalculate, "Open, calculate and discard a monthly depreciation run"),
        new(RunApprove, "Approve a depreciation run (not the person who calculated it)"),
        new(RunPost, "Send an approved depreciation run to Finance"),
        new(Export, "Download the register and reports as Excel files"),
        new(Replay, "Send the booked depreciation runs' totals again to the modules that listen to them (for a module added later)") { BlockedWhileActing = true }
    ];
}
