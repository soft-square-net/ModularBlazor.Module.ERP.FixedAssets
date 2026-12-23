using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.FixedAssets.Core;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;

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

public sealed class DepreciationRunConfiguration : IEntityTypeConfiguration<DepreciationRun>
{
    public void Configure(EntityTypeBuilder<DepreciationRun> run)
    {
        run.ToTable("depreciation_runs");
        run.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        run.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        run.Property(r => r.Currency).HasMaxLength(3);
        run.Property(r => r.CalculatedBy).HasMaxLength(100);
        run.Property(r => r.ApprovedBy).HasMaxLength(100);
        run.Property(r => r.LedgerStatus).HasConversion<string>().HasMaxLength(20);
        run.Property(r => r.LedgerEntry).HasMaxLength(50);
        run.Property(r => r.LedgerCode).HasMaxLength(50);
        run.Property(r => r.LedgerReason).HasMaxLength(500);
        run.Property(r => r.Version).IsConcurrencyToken();
        run.Ignore(r => r.Total).Ignore(r => r.ClassTotals);
        run.HasIndex(r => new { r.TenantId, r.CompanyCode, r.Year, r.Month }).IsUnique();
        run.OwnsMany(r => r.Lines, line =>
        {
            line.ToTable("depreciation_lines");
            line.WithOwner().HasForeignKey("RunId");
            line.HasKey(l => l.Id);
            line.Property(l => l.AssetNumber).HasMaxLength(Rules.CodeMaxLength);
            line.Property(l => l.ClassCode).HasMaxLength(Rules.CodeMaxLength);
            line.Property(l => l.Amount).HasPrecision(18, 2);
            line.Property(l => l.AccumulatedAfter).HasPrecision(18, 2);
            line.HasIndex("RunId", nameof(DepreciationLine.AssetNumber)).IsUnique();
        });
        run.Navigation(r => r.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class AssetDisposalConfiguration : IEntityTypeConfiguration<AssetDisposal>
{
    public void Configure(EntityTypeBuilder<AssetDisposal> d)
    {
        d.ToTable("asset_disposals");
        d.Property(x => x.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        d.Property(x => x.AssetNumber).HasMaxLength(Rules.CodeMaxLength);
        d.Property(x => x.ClassCode).HasMaxLength(Rules.CodeMaxLength);
        d.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        d.Property(x => x.Currency).HasMaxLength(3);
        foreach (var money in new[] { nameof(AssetDisposal.Cost), nameof(AssetDisposal.Accumulated), nameof(AssetDisposal.CatchUp), nameof(AssetDisposal.Proceeds) })
            d.Property(money).HasPrecision(18, 2);
        d.Property(x => x.Note).HasMaxLength(500);
        d.Property(x => x.LedgerStatus).HasConversion<string>().HasMaxLength(20);
        d.Property(x => x.LedgerEntry).HasMaxLength(50);
        d.Property(x => x.LedgerCode).HasMaxLength(50);
        d.Property(x => x.LedgerReason).HasMaxLength(500);
        d.Property(x => x.Version).IsConcurrencyToken();
        d.Ignore(x => x.BookValue).Ignore(x => x.GainOrLoss);
        d.HasIndex(x => new { x.TenantId, x.CompanyCode, x.AssetNumber }).IsUnique();
    }
}
