using System.Globalization;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.DisposalAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.RunAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Reports;

public sealed record ExportDto(string FileName, byte[] Content);

public sealed record RegisterRowDto(
    string Number, string NameEn, string NameAr, string ClassCode, DateOnly InServiceDate, decimal Cost, decimal ResidualValue, decimal Accumulated, decimal BookValue, string? Location);

public sealed record RegisterClassDto(string ClassCode, int Assets, decimal Cost, decimal Accumulated, decimal BookValue);

/// <summary>The register at the end of a month: assets in service by then and not disposed of by then, each with its depreciation to date (from its terms) and its book value.</summary>
public sealed record RegisterDto(
    string CompanyCode, string Currency, int Year, int Month, IReadOnlyList<RegisterRowDto> Rows, IReadOnlyList<RegisterClassDto> Classes, decimal Cost, decimal Accumulated, decimal BookValue);

/// <summary>One month of the depreciation report: <c>Amounts</c> follows the report's <c>Classes</c>, 0 where a class lost nothing.</summary>
public sealed record DepreciationMonthDto(int Month, bool Run, IReadOnlyList<decimal> Amounts, decimal Total);

/// <summary>The depreciation booked by approved runs in a year, per class and month. <c>Run</c> is false for a month with no approved run (its amounts are 0).</summary>
public sealed record DepreciationReportDto(
    string CompanyCode, string Currency, int Year, IReadOnlyList<string> Classes, IReadOnlyList<DepreciationMonthDto> Months, IReadOnlyList<decimal> ClassTotals, decimal Total);

public static class Reports
{
    /// <summary>The register at the end of (year, month).</summary>
    public static RegisterDto Register(string company, string currency, IEnumerable<Asset> assets, IEnumerable<AssetDisposal> disposals, int year, int month)
    {
        var end = new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
        var gone = disposals.Where(d => d.Date <= end).Select(d => d.AssetNumber).ToHashSet();
        var rows = assets.Where(a => a.InServiceDate <= end && !gone.Contains(a.Number)).OrderBy(a => a.Number)
            .Select(a =>
            {
                var accumulated = Depreciation.AccumulatedAt(a, year, month);
                return new RegisterRowDto(a.Number, a.NameEn, a.NameAr, a.ClassCode, a.InServiceDate, a.Cost, a.ResidualValue, accumulated, a.Cost - accumulated, a.Location);
            }).ToList();
        var classes = rows.GroupBy(r => r.ClassCode).OrderBy(g => g.Key)
            .Select(g => new RegisterClassDto(g.Key, g.Count(), g.Sum(r => r.Cost), g.Sum(r => r.Accumulated), g.Sum(r => r.BookValue))).ToList();
        return new RegisterDto(company, currency, year, month, rows, classes, rows.Sum(r => r.Cost), rows.Sum(r => r.Accumulated), rows.Sum(r => r.BookValue));
    }

    /// <summary>Depreciation of a year from the approved (or posted) runs.</summary>
    public static DepreciationReportDto DepreciationByMonth(string company, string currency, IEnumerable<DepreciationRun> runs, int year)
    {
        var counted = runs.Where(r => r.Year == year && r.Status is RunStatus.Approved or RunStatus.Posted).ToList();
        var classes = counted.SelectMany(r => r.Lines.Select(l => l.ClassCode)).Distinct().OrderBy(c => c).ToList();
        var months = Enumerable.Range(1, 12).Select(m =>
        {
            var run = counted.FirstOrDefault(r => r.Month == m);
            var amounts = classes.Select(c => run?.Lines.Where(l => l.ClassCode == c).Sum(l => l.Amount) ?? 0m).ToList();
            return new DepreciationMonthDto(m, run is not null, amounts, amounts.Sum());
        }).ToList();
        var totals = classes.Select((_, i) => months.Sum(m => m.Amounts[i])).ToList();
        return new DepreciationReportDto(company, currency, year, classes, months, totals, totals.Sum());
    }

    public static IReadOnlyList<Sheet> RegisterSheets(RegisterDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var title = $"{T("Asset register", "سجل الأصول")} - {r.CompanyCode} - {r.Year}-{r.Month:00} - {r.Currency}";
        var rows = new List<SheetRow>
        {
            new([title], true), new([]),
            new([T("Number", "الرقم"), T("Name", "الاسم"), T("Class", "الفئة"), T("In service", "تاريخ التشغيل"), T("Cost", "التكلفة"), T("Residual value", "القيمة التخريدية"),
                T("Accumulated depreciation", "مجمع الإهلاك"), T("Book value", "القيمة الدفترية"), T("Location", "الموقع")], true)
        };
        rows.AddRange(r.Rows.Select(x => new SheetRow([x.Number, arabic ? x.NameAr : x.NameEn, x.ClassCode, x.InServiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), x.Cost, x.ResidualValue, x.Accumulated, x.BookValue, x.Location])));
        rows.Add(new([T("Total", "الإجمالي"), null, null, null, r.Cost, r.Rows.Sum(x => x.ResidualValue), r.Accumulated, r.BookValue, null], true));
        var byClass = new List<SheetRow>
        {
            new([title], true), new([]),
            new([T("Class", "الفئة"), T("Assets", "الأصول"), T("Cost", "التكلفة"), T("Accumulated depreciation", "مجمع الإهلاك"), T("Book value", "القيمة الدفترية")], true)
        };
        byClass.AddRange(r.Classes.Select(c => new SheetRow([c.ClassCode, c.Assets, c.Cost, c.Accumulated, c.BookValue])));
        byClass.Add(new([T("Total", "الإجمالي"), r.Rows.Count, r.Cost, r.Accumulated, r.BookValue], true));
        return [new(T("Asset register", "سجل الأصول"), rows), new(T("By class", "حسب الفئة"), byClass)];
    }

    public static IReadOnlyList<Sheet> DepreciationSheets(DepreciationReportDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var title = $"{T("Depreciation", "الإهلاك")} - {r.CompanyCode} - {r.Year} - {r.Currency}";
        var rows = new List<SheetRow> { new([title], true), new([]), new([T("Month", "الشهر"), .. r.Classes.Cast<object?>(), T("Total", "الإجمالي")], true) };
        rows.AddRange(r.Months.Select(m => new SheetRow([$"{r.Year}-{m.Month:00}", .. m.Amounts.Cast<object?>(), m.Total])));
        rows.Add(new([T("Total", "الإجمالي"), .. r.ClassTotals.Cast<object?>(), r.Total], true));
        return [new(T("Depreciation", "الإهلاك"), rows)];
    }
}

internal static class ReportKeys
{
    public static ValidationError? Check(int year, int month) =>
        year is < 2000 or > 2100 ? new ValidationError("year", "The year is between 2000 and 2100.")
        : month is < 1 or > 12 ? new ValidationError("month", "The month is 1 to 12.") : null;
}

public sealed record GetRegisterQuery(string Company, int Year, int Month, bool Export = false, bool Arabic = false) : IQuery<Result<RegisterDto>>;

public sealed class GetRegisterHandler(IReadRepository<Asset> assets, IReadRepository<AssetDisposal> disposals, CompanyDirectory companies) : IQueryHandler<GetRegisterQuery, Result<RegisterDto>>
{
    public async ValueTask<Result<RegisterDto>> Handle(GetRegisterQuery query, CancellationToken ct)
    {
        if (ReportKeys.Check(query.Year, query.Month) is { } problem) return Result<RegisterDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RegisterDto>();
        var code = company.Value.Code;
        return Reports.Register(code, company.Value.BaseCurrency, await assets.ListAsync(new AssetsOfCompanySpec(code, null, null), ct),
            await disposals.ListAsync(new DisposalsOfCompanySpec(code), ct), query.Year, query.Month);
    }
}

public sealed record ExportRegisterQuery(string Company, int Year, int Month, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportRegisterHandler(ISender sender) : IQueryHandler<ExportRegisterQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportRegisterQuery query, CancellationToken ct)
    {
        var register = await sender.Send(new GetRegisterQuery(query.Company, query.Year, query.Month), ct);
        if (!register.IsSuccess) return register.As<RegisterDto, ExportDto>();
        var r = register.Value;
        return new ExportDto($"asset-register-{r.CompanyCode}-{r.Year}-{r.Month:00}.xlsx", WorkbookWriter.Write(Reports.RegisterSheets(r, query.Arabic), query.Arabic));
    }
}

public sealed record GetDepreciationQuery(string Company, int Year) : IQuery<Result<DepreciationReportDto>>;

public sealed class GetDepreciationHandler(IReadRepository<DepreciationRun> runs, CompanyDirectory companies) : IQueryHandler<GetDepreciationQuery, Result<DepreciationReportDto>>
{
    public async ValueTask<Result<DepreciationReportDto>> Handle(GetDepreciationQuery query, CancellationToken ct)
    {
        if (ReportKeys.Check(query.Year, 1) is { } problem) return Result<DepreciationReportDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DepreciationReportDto>();
        var code = company.Value.Code;
        var all = await runs.ListAsync(new RunsWithLinesOfYearSpec(code, query.Year), ct);
        return Reports.DepreciationByMonth(code, company.Value.BaseCurrency, all, query.Year);
    }
}

public sealed record ExportDepreciationQuery(string Company, int Year, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportDepreciationHandler(ISender sender) : IQueryHandler<ExportDepreciationQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportDepreciationQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetDepreciationQuery(query.Company, query.Year), ct);
        if (!report.IsSuccess) return report.As<DepreciationReportDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"depreciation-{r.CompanyCode}-{r.Year}.xlsx", WorkbookWriter.Write(Reports.DepreciationSheets(r, query.Arabic), query.Arabic));
    }
}
