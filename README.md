# ModularBlazor.Module.ERP.FixedAssets

Fixed assets for the ModularBlazor ERP: the asset register and monthly depreciation, booked through Finance. See `erp-architecture-plan.md`, phase 10 (slices FA0 to FA5).

**Status: FA1 built (module version 0.2.0).** The module with its asset classes and the asset register: classes with default terms, assets with cost, residual value, in-service date and their own terms, search and paging, Excel/CSV import with preview. Nothing is depreciated yet (FA2).

## Plan

| Slice | Delivers |
| --- | --- |
| FA0 **Done** | This repo: the module, company copy, permissions, an empty page; the eleventh module of the Suite (pushed, CI green) |
| FA1 **Built (local)** | Asset classes (default life, method, rate) and the register: cost, in-service date, residual value, class, location text, status; Excel import. The optional link to an Organization unit is **not built**: the location is free text, and the unit link waits until someone asks for it |
| FA2 | Depreciation: monthly amounts (straight line, declining balance), a run per month approved by a second person, sent to Finance as one entry with totals per class (document type `asset-depreciation`, roles, never accounts) |
| FA3 | Disposal and sale: depreciation caught up to the month, gain or loss against the proceeds (document type `asset-disposal`) |
| FA4 | Register with book value, depreciation by class and month, Excel; an event for Reporting's dashboard |
| FA5 | Run in the Suite against a purchase bill and the ledger; replay for a module added later |

Assumed until answered: the purchase of an asset is booked by Finance's bill as today and the register only records it; the accountant sets the posting rules and the depreciation rates by class; depreciation starts in the month the asset is put in service. Owner steps: the rates, month of purchase or month after, opening book value for assets bought before the system.

## FA1: asset classes and the register

Permissions: `erp-fixedassets.read` (dashboard), `erp-fixedassets.assets.read` (register and classes), `erp-fixedassets.assets.write` (register, change, import), `erp-fixedassets.classes.write` (classes), `erp-fixedassets.export` (declared; nothing offers it before FA4).

- **Asset class** (per company, code `VEH`): names (Arabic/English), method (`straight-line` or `declining-balance`), life in months (1 to 1200), yearly rate (declining balance only, above 0 up to 100, two decimals). **No rate is built in**: the accountant sets them. A class is deactivated, never deleted. Changing a class never changes an asset already registered: an asset copies the terms when it is registered.
- **Asset** (per company, number `A-001`): names, class, cost (more than 0), residual value (0 up to the cost), in-service date (1990-2100), its own terms (from the class unless typed), location text, reference (the purchase bill number, nothing is checked against Finance), notes, status (`active`; `disposed` comes with FA3). A disposed asset cannot be changed. The purchase itself is booked by Finance's bill as usual.
- **API** (`/api/erp-fixedassets`): `GET/POST classes/{company}`, `PUT classes/{company}/{code}` (`{version, input, isActive}`); `GET assets/{company}?search=&status=&page=&pageSize=` (1 to 200 per page, search on number or either name), `GET/PUT assets/{company}/{number}`, `POST assets/{company}` (`{number, input}`), `POST assets/{company}/import` (`{content, preview}`). A stale `version` is a 409.
- **Import**: an `.xlsx` or CSV file (2 MB, 5000 rows) with the columns Number, Name (English), Name (Arabic), Class, Cost, Residual value, In service, Location, Reference. The date is `2026-01-31` or an Excel date. Each asset takes the terms of its class. All or nothing: a problem in any row (named by row) saves nothing; numbers already in the register are skipped. The reader is copied from Finance (no spreadsheet library).
- **Screens**: Asset register (`/erp-fixedassets/assets`) and Asset classes (`/erp-fixedassets/classes`). **Plain markup, not MudTail**, except the page header: MudTail has no list with row actions, no form components and no file input yet.
- Tests: 29 unit, 11 integration (PostgreSQL), 12 Admin. Migration `AssetRegister` for the four engines (tested on PostgreSQL only). Not yet run in the Suite.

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
