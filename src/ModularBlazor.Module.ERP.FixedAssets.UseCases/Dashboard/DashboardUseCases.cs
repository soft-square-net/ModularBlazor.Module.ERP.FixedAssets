using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Dashboard;

/// <summary>One figure on the dashboard. There are none in R0; R4 adds cash, receivables, payables, sales, stock, payroll and pipeline.</summary>
public sealed record DashboardTileDto(string Code, string TitleEn, string TitleAr, string Value, string? DrillTo);

/// <summary>The owner dashboard of a company, in the company's currency. <c>Tiles</c> is empty until R4.</summary>
public sealed record DashboardDto(string CompanyCode, string NameEn, string NameAr, string BaseCurrency, DateTimeOffset GeneratedAt, IReadOnlyList<DashboardTileDto> Tiles);

public sealed record GetDashboardQuery(string Company) : IQuery<Result<DashboardDto>>;

public sealed class GetDashboardHandler(CompanyDirectory companies, TimeProvider clock) : IQueryHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public async ValueTask<Result<DashboardDto>> Handle(GetDashboardQuery query, CancellationToken ct)
    {
        // The company check is the one every module's reads make: the copy, else MasterData as the caller (it decides who may see a company).
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DashboardDto>();
        var c = company.Value;
        return new DashboardDto(c.Code, c.NameEn, c.NameAr, c.BaseCurrency, clock.GetUtcNow(), []);
    }
}
