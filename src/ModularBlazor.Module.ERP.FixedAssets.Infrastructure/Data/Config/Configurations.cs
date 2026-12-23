using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.FixedAssets.Core;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class AssetClassConfiguration : IEntityTypeConfiguration<AssetClass>
{
    public void Configure(EntityTypeBuilder<AssetClass> item)
    {
        item.ToTable("asset_classes");
        item.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        item.Property(c => c.Code).HasMaxLength(Rules.CodeMaxLength);
        item.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        item.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        item.Property(c => c.Method).HasConversion<int>();
        item.Property(c => c.RatePercent).HasPrecision(5, 2);
        item.HasIndex(c => new { c.TenantId, c.CompanyCode, c.Code }).IsUnique();
    }
}

public sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> asset)
    {
        asset.ToTable("assets");
        asset.Property(a => a.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        asset.Property(a => a.Number).HasMaxLength(Rules.CodeMaxLength);
        asset.Property(a => a.NameEn).HasMaxLength(Rules.NameMaxLength);
        asset.Property(a => a.NameAr).HasMaxLength(Rules.NameMaxLength);
        asset.Property(a => a.ClassCode).HasMaxLength(Rules.CodeMaxLength);
        asset.Property(a => a.Cost).HasPrecision(18, 2);
        asset.Property(a => a.ResidualValue).HasPrecision(18, 2);
        asset.Property(a => a.Method).HasConversion<int>();
        asset.Property(a => a.RatePercent).HasPrecision(5, 2);
        asset.Property(a => a.Location).HasMaxLength(200);
        asset.Property(a => a.Reference).HasMaxLength(100);
        asset.Property(a => a.Notes).HasMaxLength(500);
        asset.Property(a => a.Status).HasConversion<int>();
        asset.HasIndex(a => new { a.TenantId, a.CompanyCode, a.Number }).IsUnique();
    }
}
