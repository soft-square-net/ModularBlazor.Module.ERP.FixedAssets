using System.Globalization;
using ModularBlazor.Module.ERP.FixedAssets.Core;
using ModularBlazor.Module.ERP.FixedAssets.Core.AssetAggregate;
using ModularBlazor.Module.ERP.FixedAssets.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.FixedAssets.UseCases.Companies;

namespace ModularBlazor.Module.ERP.FixedAssets.UseCases.Assets;

public sealed record ImportProblem(int Row, string Message);

/// <param name="Added">Assets the file adds (or added).</param>
/// <param name="Skipped">Numbers already in the register, left as they are.</param>
/// <param name="Problems">Anything here means nothing was saved.</param>
public sealed record ImportResult(int Added, IReadOnlyList<string> Skipped, IReadOnlyList<ImportProblem> Problems, bool Saved);

/// <summary>
/// Turns rows into assets. The first row names the columns: Number, Name (English), Name (Arabic), Class, Cost, Residual value, In service, Location, Reference.
/// The asset takes the terms of its class. The date is written 2026-01-31 or is an Excel date.
/// </summary>
internal static class AssetImport
{
    private static readonly Dictionary<string, string[]> Headers = new()
    {
        ["number"] = ["number", "asset number", "code", "asset code", "رقم الأصل", "الكود"],
        ["en"] = ["name (english)", "name", "english name", "nameen", "الاسم بالإنجليزية"],
        ["ar"] = ["name (arabic)", "arabic name", "namear", "الاسم", "اسم الأصل", "الاسم بالعربية"],
        ["class"] = ["class", "asset class", "الفئة"],
        ["cost"] = ["cost", "التكلفة"],
        ["residual"] = ["residual value", "residual", "salvage", "القيمة التخريدية"],
        ["date"] = ["in service", "in-service date", "in service date", "date", "تاريخ التشغيل"],
        ["location"] = ["location", "الموقع"],
        ["reference"] = ["reference", "bill", "المرجع"]
    };

    public static (List<Asset> Assets, List<string> Skipped, List<ImportProblem> Problems) Build(
        string company, IReadOnlyList<IReadOnlyList<string>> sheet, IReadOnlySet<string> existing, IReadOnlyDictionary<string, AssetClass> classes)
    {
        List<Asset> assets = [];
        List<string> skipped = [];
        List<ImportProblem> problems = [];
        if (sheet.Count < 2) return (assets, skipped, [new(1, "The file has no assets.")]);

        var names = sheet[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var columns = Headers.ToDictionary(h => h.Key, h => names.FindIndex(h.Value.Contains));
        foreach (var required in new[] { "number", "class", "cost", "date" })
            if (columns[required] < 0) return (assets, skipped, [new(1, $"The first row must name the columns Number, Class, Cost and In service (missing: {required}).")]);
        if (columns["en"] < 0 && columns["ar"] < 0) return (assets, skipped, [new(1, "The first row must name a name column.")]);

        string Cell(IReadOnlyList<string> row, string column) =>
            columns[column] >= 0 && columns[column] < row.Count ? row[columns[column]].Trim() : "";

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < sheet.Count; i++)
        {
            var row = sheet[i];
            var line = i + 1;
            if (row.All(c => string.IsNullOrWhiteSpace(c))) continue;
            try
            {
                var number = Rules.Code(Cell(row, "number"));
                if (existing.Contains(number)) { skipped.Add(number); continue; }
                if (!seen.Add(number)) { problems.Add(new(line, $"{number} is in the file twice.")); continue; }
                var classCode = Rules.Code(Cell(row, "class"));
                if (!classes.TryGetValue(classCode, out var cls)) { problems.Add(new(line, $"There is no asset class {classCode}.")); continue; }
                if (!cls.IsActive) { problems.Add(new(line, $"The class {classCode} is not active.")); continue; }
                if (!Amount(Cell(row, "cost"), out var cost)) { problems.Add(new(line, "The cost is not a number.")); continue; }
                var residual = 0m;
                if (Cell(row, "residual").Length > 0 && !Amount(Cell(row, "residual"), out residual)) { problems.Add(new(line, "The residual value is not a number.")); continue; }
                if (!Date(Cell(row, "date"), out var date)) { problems.Add(new(line, "The in-service date is not a date (write it 2026-01-31).")); continue; }
                assets.Add(Asset.Create(company, number,
                    new(Cell(row, "en"), Cell(row, "ar"), cls.Code, cost, residual, date, cls.Terms, Cell(row, "location"), Cell(row, "reference"), null)));
            }
            catch (DomainException e) { problems.Add(new(line, e.Message)); }
        }
        return (assets, skipped, problems);
    }

    private static bool Amount(string text, out decimal value) =>
        decimal.TryParse(text.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private static bool Date(string text, out DateOnly date)
    {
        if (DateOnly.TryParseExact(text, ["yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return true;
        // An Excel date is a day count from 1899-12-30.
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 10000 and < 80000)
        {
            date = DateOnly.FromDateTime(DateTime.FromOADate(Math.Floor(serial)));
            return true;
        }
        return false;
    }
}

public sealed record ImportAssetsCommand(string Company, byte[] File, bool Preview) : ICommand<Result<ImportResult>>;

public sealed class ImportAssetsHandler(IRepository<Asset> assets, IReadRepository<Core.AssetAggregate.AssetClass> classes, CompanyDirectory companies)
    : ICommandHandler<ImportAssetsCommand, Result<ImportResult>>
{
    public async ValueTask<Result<ImportResult>> Handle(ImportAssetsCommand command, CancellationToken ct)
    {
        var found = await companies.FindAsync(command.Company, ct);
        if (!found.IsSuccess) return found.As<CompanyCopy, ImportResult>();

        IReadOnlyList<IReadOnlyList<string>> sheet;
        try { sheet = SheetReader.Read(command.File); }
        catch (SheetException e) { return Result<ImportResult>.Invalid(new ValidationError("file", e.Message)); }

        var code = found.Value.Code;
        var existing = (await assets.ListAsync(new AssetsOfCompanySpec(code, null, null), ct)).Select(a => a.Number).ToHashSet();
        var known = (await classes.ListAsync(new ClassesOfCompanySpec(code), ct)).ToDictionary(c => c.Code);
        var (added, skipped, problems) = AssetImport.Build(code, sheet, existing, known);

        // All or nothing: half a register is harder to repair than a corrected file.
        if (command.Preview || problems.Count > 0 || added.Count == 0)
            return new ImportResult(added.Count, skipped, problems, false);

        await assets.AddRangeAsync(added, ct);
        return new ImportResult(added.Count, skipped, problems, true);
    }
}
