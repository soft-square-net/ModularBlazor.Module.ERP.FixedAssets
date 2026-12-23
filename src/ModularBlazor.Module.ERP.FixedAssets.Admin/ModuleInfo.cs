using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-fixedassets.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "FixedAssets", Layout = "default", RoutePrefixes = new[] { "erp-fixedassets" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.FixedAssets.Client" }, Styles = new[] { "erp-fixedassets.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("fixedassets", "FixedAssets", Icon = "chart-bar", Order = 60)]
[assembly: MenuLink("erp-fixedassets-dashboard", "Dashboard", "erp-fixedassets/dashboard", Parent = "fixedassets", Order = 0)]
[assembly: MenuLink("erp-fixedassets-assets", "Asset register", "erp-fixedassets/assets", Parent = "fixedassets", Order = 10)]
[assembly: MenuLink("erp-fixedassets-classes", "Asset classes", "erp-fixedassets/classes", Parent = "fixedassets", Order = 20)]
[assembly: MenuLink("erp-fixedassets-runs", "Depreciation runs", "erp-fixedassets/runs", Parent = "fixedassets", Order = 30)]
[assembly: MenuLink("erp-fixedassets-reports", "Asset reports", "erp-fixedassets/reports", Parent = "fixedassets", Order = 50)]
[assembly: MenuLink("erp-fixedassets-disposals", "Disposals", "erp-fixedassets/disposals", Parent = "fixedassets", Order = 40)]
