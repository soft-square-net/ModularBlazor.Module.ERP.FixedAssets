using System.Globalization;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Reports;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Dashboard;

/// <summary>One figure on the dashboard.</summary>
public sealed record DashboardTileDto(string Code, string TitleEn, string TitleAr, string Value, string? DrillTo);

/// <summary>The owner dashboard of a company, in the company's currency. <c>Tiles</c> is empty until the company has an asset.</summary>
public sealed record DashboardDto(string CompanyCode, string NameEn, string NameAr, string BaseCurrency, DateTimeOffset GeneratedAt, IReadOnlyList<DashboardTileDto> Tiles);

public sealed record GetDashboardQuery(string Company) : IQuery<Result<DashboardDto>>;

public sealed class GetDashboardHandler(
    CompanyDirectory companies, IReadRepository<Asset> assets, IReadRepository<AssetDisposal> disposals, IReadRepository<DepreciationRun> runs, TimeProvider clock)
    : IQueryHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public async ValueTask<Result<DashboardDto>> Handle(GetDashboardQuery query, CancellationToken ct)
    {
        // The company check is the one every module's reads make: the copy, else MasterData as the caller (it decides who may see a company).
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DashboardDto>();
        var c = company.Value;
        var now = clock.GetUtcNow();
        var all = await assets.ListAsync(new AssetsOfCompanySpec(c.Code, null, null), ct);
        if (all.Count == 0) return new DashboardDto(c.Code, c.NameEn, c.NameAr, c.BaseCurrency, now, []);

        var register = Reports.Reports.Register(c.Code, c.BaseCurrency, all, await disposals.ListAsync(new DisposalsOfCompanySpec(c.Code), ct), now.Year, now.Month);
        var year = Reports.Reports.DepreciationByMonth(c.Code, c.BaseCurrency, await runs.ListAsync(new RunsWithLinesOfYearSpec(c.Code, now.Year), ct), now.Year);
        var last = await runs.FirstOrDefaultAsync(new LatestApprovedRunSpec(c.Code), ct);
        string Money(decimal amount) => $"{amount.ToString("N2", CultureInfo.InvariantCulture)} {c.BaseCurrency}";

        return new DashboardDto(c.Code, c.NameEn, c.NameAr, c.BaseCurrency, now,
        [
            new("assets", "Assets in service", "الأصول العاملة", register.Rows.Count.ToString(CultureInfo.InvariantCulture), "erp-fixedassets/assets"),
            new("cost", "Cost of assets", "تكلفة الأصول", Money(register.Cost), "erp-fixedassets/assets"),
            new("book-value", "Book value", "القيمة الدفترية", Money(register.BookValue), "erp-fixedassets/reports"),
            new("depreciation-year", $"Depreciation {now.Year}", $"إهلاك {now.Year}", Money(year.Total), "erp-fixedassets/reports"),
            new("last-run", "Latest approved run", "آخر دورة معتمدة", last is null ? "-" : $"{last.Year}-{last.Month:00}", "erp-fixedassets/runs")
        ]);
    }
}
