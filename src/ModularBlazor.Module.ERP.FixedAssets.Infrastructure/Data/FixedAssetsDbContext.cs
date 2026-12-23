using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_fixedassets" in each tenant's database (table prefix on engines without schemas). The platform's
/// <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the tenant on save and dispatches domain events.
/// The mappings are the <c>IEntityTypeConfiguration</c> classes in <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// The module publishes the posting request of a depreciation run (outbox) and takes Finance's answers (inbox).
/// </summary>
public sealed class FixedAssetsDbContext(DbContextOptions<FixedAssetsDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_fixedassets";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<AssetClass> AssetClasses => Set<AssetClass>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<DepreciationRun> Runs => Set<DepreciationRun>();
    public DbSet<AssetDisposal> Disposals => Set<AssetDisposal>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
