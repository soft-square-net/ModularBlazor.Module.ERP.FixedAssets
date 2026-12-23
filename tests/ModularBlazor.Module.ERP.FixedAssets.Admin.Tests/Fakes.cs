using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.FixedAssets.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class FixedAssetsTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected FixedAssetsTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The body of every call that had one, with its method and path.</summary>
    public List<(string Method, string Path, string Body)> Bodies { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP" } ]
            """,
        ["/api/erp-fixedassets/classes/HQ"] = """
            [ { "companyCode": "HQ", "code": "VEH", "nameEn": "Vehicles", "nameAr": "مركبات", "method": "straight-line", "lifeMonths": 60, "ratePercent": 0, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "IT", "nameEn": "Computers", "nameAr": "حاسبات", "method": "declining-balance", "lifeMonths": 36, "ratePercent": 30, "isActive": true, "version": 2 } ]
            """,
        ["/api/erp-fixedassets/assets/HQ"] = """
            { "items": [ { "companyCode": "HQ", "number": "A1", "nameEn": "Delivery van", "nameAr": "سيارة توصيل", "classCode": "VEH", "cost": 100000, "residualValue": 10000,
                           "inServiceDate": "2026-03-01", "method": "straight-line", "lifeMonths": 60, "ratePercent": 0, "location": "Cairo", "reference": null, "notes": null, "status": "active", "version": 0 } ],
              "page": 1, "pageSize": 20, "total": 1 }
            """,
        ["POST /api/erp-fixedassets/assets/HQ/import"] = """
            { "added": 2, "skipped": ["A1"], "problems": [], "saved": false }
            """,
        ["POST /api/erp-fixedassets/assets/HQ"] = """
            { "companyCode": "HQ", "number": "A2", "nameEn": "x", "nameAr": "x", "classCode": "VEH", "cost": 1, "residualValue": 0, "inServiceDate": "2026-03-01", "method": "straight-line", "lifeMonths": 60, "ratePercent": 0, "status": "active", "version": 0 }
            """,
        ["POST /api/erp-fixedassets/classes/HQ"] = """
            { "companyCode": "HQ", "code": "NEW", "nameEn": "x", "nameAr": "x", "method": "straight-line", "lifeMonths": 12, "ratePercent": 0, "isActive": true, "version": 0 }
            """,
        ["/api/erp-fixedassets/runs/HQ"] = """
            [ { "companyCode": "HQ", "year": 2027, "month": 3, "status": "calculated", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 1, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null } ]
            """,
        ["/api/erp-fixedassets/runs/HQ/2027/3"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "status": "calculated", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 1, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["POST /api/erp-fixedassets/runs/HQ/2027/3"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "status": "draft", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 0, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["POST /api/erp-fixedassets/runs/HQ/2027/3/calculate"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "status": "calculated", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 1, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["POST /api/erp-fixedassets/runs/HQ/2027/3/approve"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "status": "approved", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 2, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["POST /api/erp-fixedassets/runs/HQ/2027/3/post"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "status": "approved", "currency": "EGP", "calculatedAt": "2027-04-01T09:00:00+00:00", "calculatedBy": "ann", "approvedAt": null, "approvedBy": null,
              "assetCount": 2, "total": 2000, "classes": [ { "classCode": "IT", "assets": 1, "amount": 1000 }, { "classCode": "VEH", "assets": 1, "amount": 1000 } ],
              "lines": [ { "assetNumber": "A1", "classCode": "VEH", "amount": 1000, "accumulatedAfter": 13000 }, { "assetNumber": "A2", "classCode": "IT", "amount": 1000, "accumulatedAfter": 3000 } ],
              "version": 3, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["/api/erp-fixedassets/disposals/HQ"] = """
            [ { "companyCode": "HQ", "assetNumber": "A1", "classCode": "VEH", "kind": "sale", "date": "2027-04-20", "currency": "EGP", "cost": 60000, "accumulated": 14000, "catchUp": 2000, "bookValue": 46000,
              "proceeds": 50000, "gainOrLoss": 4000, "note": null, "version": 2, "ledgerStatus": "rejected", "ledgerEntry": null, "ledgerCode": "no-rule", "ledgerReason": "No rule for asset-cost." } ]
            """,
        ["/api/erp-fixedassets/disposals/HQ/A1/preview"] = """
            { "cost": 60000, "accumulated": 14000, "catchUp": 2000, "bookValue": 46000, "proceeds": 50000, "gainOrLoss": 4000 }
            """,
        ["POST /api/erp-fixedassets/disposals/HQ/A1"] = """
            { "companyCode": "HQ", "assetNumber": "A1", "classCode": "VEH", "kind": "sale", "date": "2027-04-20", "currency": "EGP", "cost": 60000, "accumulated": 14000, "catchUp": 2000, "bookValue": 46000,
              "proceeds": 50000, "gainOrLoss": 4000, "note": null, "version": 1, "ledgerStatus": "pending", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["POST /api/erp-fixedassets/disposals/HQ/A1/post"] = """
            { "companyCode": "HQ", "assetNumber": "A1", "classCode": "VEH", "kind": "sale", "date": "2027-04-20", "currency": "EGP", "cost": 60000, "accumulated": 14000, "catchUp": 2000, "bookValue": 46000,
              "proceeds": 50000, "gainOrLoss": 4000, "note": null, "version": 3, "ledgerStatus": "pending", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null }
            """,
        ["/api/erp-fixedassets/reports/HQ/register"] = """
            { "companyCode": "HQ", "currency": "EGP", "year": 2027, "month": 3,
              "rows": [ { "number": "A1", "nameEn": "Van", "nameAr": "عربة", "classCode": "VEH", "inServiceDate": "2026-03-01", "cost": 60000, "residualValue": 0, "accumulated": 13000, "bookValue": 47000, "location": "Cairo" } ],
              "classes": [ { "classCode": "VEH", "assets": 1, "cost": 60000, "accumulated": 13000, "bookValue": 47000 } ], "cost": 60000, "accumulated": 13000, "bookValue": 47000 }
            """,
        ["/api/erp-fixedassets/reports/HQ/register/export"] = """
            { "fileName": "asset-register-HQ-2027-03.xlsx", "content": "UEsDBA==" }
            """,
        ["/api/erp-fixedassets/reports/HQ/depreciation"] = """
            { "companyCode": "HQ", "currency": "EGP", "year": 2027, "classes": [ "VEH" ],
              "months": [ { "month": 1, "run": true, "amounts": [ 1000 ], "total": 1000 }, { "month": 2, "run": false, "amounts": [ 0 ], "total": 0 } ], "classTotals": [ 1000 ], "total": 1000 }
            """,
        ["/api/erp-fixedassets/dashboard/HQ"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP", "generatedAt": "2027-03-15T09:00:00+00:00", "tiles": [] }
            """,
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is { } content) Bodies.Add((request.Method.Method, path, content.ReadAsStringAsync(cancellationToken).Result));
        return Task.FromResult(Answers.TryGetValue(request.Method.Method + " " + path, out var json) || Answers.TryGetValue(path, out json)
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && !path.EndsWith("/import") && !path.EndsWith("/calculate") && !path.EndsWith("/approve") && !path.EndsWith("/post") ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
