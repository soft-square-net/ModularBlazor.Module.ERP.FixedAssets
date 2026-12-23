# ModularBlazor.Module.ERP.FixedAssets

Fixed assets for the ModularBlazor ERP: the asset register and monthly depreciation, booked through Finance. See `erp-architecture-plan.md`, phase 10 (slices FA0 to FA5).

**Status: FA0 (module version 0.1.0).** The module from the template (copied from Reporting's first slice): the company copy from MasterData, the permissions `erp-fixedassets.read` and `.export`, an empty page. Nothing is calculated yet.

## Plan

| Slice | Delivers |
| --- | --- |
| FA0 **Done (local)** | This repo: the module, company copy, permissions, an empty page; to be added to the Suite as the eleventh module |
| FA1 | Asset classes (default life, method, rate) and the register: cost, in-service date, residual value, class, location, optional Organization unit, status; Excel import |
| FA2 | Depreciation: monthly amounts (straight line, declining balance), a run per month approved by a second person, sent to Finance as one entry with totals per class (document type `asset-depreciation`, roles, never accounts) |
| FA3 | Disposal and sale: depreciation caught up to the month, gain or loss against the proceeds (document type `asset-disposal`) |
| FA4 | Register with book value, depreciation by class and month, Excel; an event for Reporting's dashboard |
| FA5 | Run in the Suite against a purchase bill and the ledger; replay for a module added later |

Assumed until answered: the purchase of an asset is booked by Finance's bill as today and the register only records it; the accountant sets the posting rules and the depreciation rates by class; depreciation starts in the month the asset is put in service. Owner steps: the rates, month of purchase or month after, opening book value for assets bought before the system.

## Layout

Same layers as the other ERP modules: `Core` (company copy), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoint), `Client` (NSwag client from `src/openapi/erp-fixedassets.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-fixedassets`; settings section `FixedAssets` (`ApiBaseUrl`); schema `erp_fixedassets`; API under `/api/erp-fixedassets`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.FixedAssets.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.FixedAssets.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.FixedAssets.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.FixedAssets.Admin.Tests
```
