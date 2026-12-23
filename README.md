# ModularBlazor.Module.ERP.FixedAssets

Fixed assets for the ModularBlazor ERP: the asset register and monthly depreciation, booked through Finance. See `erp-architecture-plan.md`, phase 10 (slices FA0 to FA5).

**Status: FA5 built (module version 0.6.0), the module is complete for its first release.** Asset classes, the register with import (FA1) and the monthly depreciation run (FA2), both pushed; selling or scrapping an asset with its entry in Finance (FA3, pushed), the reports, dashboard and Reporting event (FA4, pushed), and the replay and the Suite walk (FA5, not pushed).

## Plan

| Slice | Delivers |
| --- | --- |
| FA0 **Done** | This repo: the module, company copy, permissions, an empty page; the eleventh module of the Suite (pushed, CI green) |
| FA1 **Done** | Asset classes (default life, method, rate) and the register: cost, in-service date, residual value, class, location text, status; Excel import. The optional link to an Organization unit is **not built**: the location is free text, and the unit link waits until someone asks for it |
| FA2 **Done** | Depreciation: monthly amounts (straight line, declining balance), a run per month approved by a second person, sent to Finance as one entry with totals per class (document type `asset-depreciation`, roles, never accounts) |
| FA3 **Done** | Disposal and sale: depreciation caught up to the month, gain or loss against the proceeds (document type `asset-disposal`) |
| FA4 **Done** | Register with book value, depreciation by class and month, Excel; an event for Reporting's dashboard |
| FA5 **Built (local)** | Run in the Suite against a purchase bill and the ledger; replay for a module added later |

Assumed until answered: the purchase of an asset is booked by Finance's bill as today and the register only records it; the accountant sets the posting rules and the depreciation rates by class; depreciation starts in the month the asset is put in service. Owner steps: the rates, month of purchase or month after, opening book value for assets bought before the system.

## FA1: asset classes and the register

Permissions: `erp-fixedassets.read` (dashboard), `erp-fixedassets.assets.read` (register and classes), `erp-fixedassets.assets.write` (register, change, import), `erp-fixedassets.classes.write` (classes), `erp-fixedassets.export` (declared; nothing offers it before FA4).

- **Asset class** (per company, code `VEH`): names (Arabic/English), method (`straight-line` or `declining-balance`), life in months (1 to 1200), yearly rate (declining balance only, above 0 up to 100, two decimals). **No rate is built in**: the accountant sets them. A class is deactivated, never deleted. Changing a class never changes an asset already registered: an asset copies the terms when it is registered.
- **Asset** (per company, number `A-001`): names, class, cost (more than 0), residual value (0 up to the cost), in-service date (1990-2100), its own terms (from the class unless typed), location text, reference (the purchase bill number, nothing is checked against Finance), notes, status (`active`; `disposed` comes with FA3). A disposed asset cannot be changed. The purchase itself is booked by Finance's bill as usual.
- **API** (`/api/erp-fixedassets`): `GET/POST classes/{company}`, `PUT classes/{company}/{code}` (`{version, input, isActive}`); `GET assets/{company}?search=&status=&page=&pageSize=` (1 to 200 per page, search on number or either name), `GET/PUT assets/{company}/{number}`, `POST assets/{company}` (`{number, input}`), `POST assets/{company}/import` (`{content, preview}`). A stale `version` is a 409.
- **Import**: an `.xlsx` or CSV file (2 MB, 5000 rows) with the columns Number, Name (English), Name (Arabic), Class, Cost, Residual value, In service, Location, Reference. The date is `2026-01-31` or an Excel date. Each asset takes the terms of its class. All or nothing: a problem in any row (named by row) saves nothing; numbers already in the register are skipped. The reader is copied from Finance (no spreadsheet library).
- **Screens**: Asset register (`/erp-fixedassets/assets`) and Asset classes (`/erp-fixedassets/classes`). **Plain markup, not MudTail**, except the page header: MudTail has no list with row actions, no form components and no file input yet.
- Tests: 29 unit, 11 integration (PostgreSQL), 12 Admin. Migration `AssetRegister` for the four engines (tested on PostgreSQL only). Not yet run in the Suite.

## FA2: the monthly depreciation run

Permissions: `erp-fixedassets.runs.read`, `.runs.calculate` (open, calculate, discard), `.runs.approve`, `.runs.post`.

- **The maths** (pure, from the asset's own terms, no history): month 1 is the in-service month (whatever the day). Straight line: total after n months = (cost - residual) x n / life, rounded to 2 decimals, so the months add up exactly to cost less residual. Declining balance: book value after n months = cost x (1 - yearly rate / 12)^n, never below the residual value; at the end of the life either method is down to the residual value. A month's amount is the difference of two totals; nothing after the life ends. **Assumption, to confirm with the accountant:** depreciation starts in the in-service month, and the first run of a company depreciates only its own month (no catch-up for earlier months).
- **A run** is for one company and month: Draft, Calculated (as often as needed; every active asset, one line each with the month's amount and the total depreciation to date), Approved (locks it), Posted (Finance wrote the entry). Whoever calculated it cannot approve it; approving also checks the register is as it was at the calculation (else 409, calculate again). A run is discarded only before approval.
- **Order:** a company's first run may be for any month that has begun; every later run is for the month after the latest, so no month is skipped. Disposed assets are left out (FA3).
- **Finance:** an approved run is sent with `erp-fixedassets.posting-requested.v1` for document type **`asset-depreciation`**, dated the last day of the month: for each class, one `depreciation-expense` line and one `accumulated-depreciation` line with the class code as the line's cost centre label. **The accountant must add two posting rules for the document type** (`depreciation-expense` debit, `accumulated-depreciation` credit) before the first send, else Finance refuses and the run shows why and can be sent again. Finance's answers (`entry-posted`, `posting-rejected`) mark the run Posted or Refused; an answer to an older send is ignored. The request is saved with the run in one transaction.
- **API** (`/api/erp-fixedassets/runs`): `GET {company}`, `GET/POST/DELETE {company}/{year}/{month}`, `POST .../calculate|approve|post` with `{version}`.
- **Screen**: Depreciation runs (`/erp-fixedassets/runs`): list, start a run, totals per class (plain table), the asset lines in MudTail's data table, and the action buttons. Plain markup for the run list and forms (no MudTail list with row actions or form components yet).
- Tests: 39 unit, 17 integration (PostgreSQL, with the platform's real outbox), 18 Admin. Migration `DepreciationRuns` for the four engines (PostgreSQL tested). Not yet run in the Suite.

## FA3: selling or scrapping an asset

Permissions: `erp-fixedassets.disposals.read`, `.disposals.write` (dispose, send again).

- **Figures** (`Disposal.Figures`): depreciation runs to the **end of the disposal month** (an asset depreciates in the month it enters service and in the month it leaves). Runs cover the months up to the latest approved one; the rest up to the disposal month is **catch-up**, booked with the disposal. With no approved run yet only the disposal month is caught up (the same rule as a first run). Book value = cost - all depreciation to the disposal month; **gain or loss = proceeds - book value**. A scrap has no proceeds. A disposal cannot be dated in the future, before the asset's in-service date, or before the month of the latest approved run.
- **What happens** (one transaction): the asset becomes Disposed (no more changes, no more depreciation: later runs leave it out), the disposal keeps its figures, and the request goes to Finance. One disposal per asset, kept for ever.
- **Finance**: document type **`asset-disposal`**, dated the disposal date, id `COMPANY:ASSET`. Each role is of the side the company's posting rule gives it, a negative amount takes the other side. Lines (zero ones left out), all with the class code as cost centre label: `depreciation-expense` (debit side) + catch-up; `accumulated-depreciation` (credit side) + catch-up and - all depreciation (the whole accumulated is taken back); `asset-cost` (debit side) - cost; `disposal-proceeds` (debit side) + proceeds; `loss-on-disposal` (debit side) or `gain-on-disposal` (credit side). They balance by construction. **The accountant must add rules for `asset-cost`, `disposal-proceeds`, `gain-on-disposal` and `loss-on-disposal`** (and the two depreciation roles of FA2) for `asset-disposal` before the first disposal; a refusal shows the reason and the disposal can be sent again.
- **API** (`/api/erp-fixedassets/disposals`): `GET {company}`, `GET {company}/{asset}`, `GET {company}/{asset}/preview?date=&proceeds=` (the figures, nothing saved), `POST {company}/{asset}` (`{version, input: {kind: sale|scrap, date, proceeds, note}}`, the version is the asset's), `POST {company}/{asset}/post` (`{version}`, sends a refused one again).
- **Screens**: "Sell or scrap" on a row of the register opens a form that must show the figures before it can be saved; the Disposals page lists them with their Finance status. Plain markup (no MudTail form or list components yet).
- **Not built**: undoing a disposal (a wrongly disposed asset is corrected by the accountant in Finance for now), a second person's approval of a disposal, and assets bought before the system (no opening accumulated depreciation, see owner steps).
- Tests: 50 unit, 21 integration (PostgreSQL, real outbox), 22 Admin. Migration `AssetDisposals` for the four engines (PostgreSQL tested). Not yet run in the Suite.

## FA4: reports, dashboard and the event for Reporting

Permissions used: `assets.read` (register), `runs.read` (depreciation), `export` (Excel files).

- **Register** `GET /api/erp-fixedassets/reports/{company}/register?year=&month=`: the assets in service at the end of the month and not disposed of by then, each with cost, accumulated depreciation to that month (from the asset's own terms, so it works for any past month) and book value; totals and a summary per class. `.../register/export?year=&month=&arabic=` gives the same as an Excel file (two sheets: register, by class).
- **Depreciation** `GET .../reports/{company}/depreciation?year=`: per class and month, **only from approved (or posted) runs**, so a month with no approved run shows 0 and is marked not run. `.../depreciation/export` is the Excel file.
- **Dashboard** (`GET /api/erp-fixedassets/dashboard/{company}`): once a company has an asset it has five tiles: assets in service, cost, book value (this month), depreciation this year, latest approved run. Before that it stays empty.
- **Event for Reporting** `erp-fixedassets.depreciation-posted.v1`: published when Finance's answer says a run is booked: company, year, month, currency, entry number, total and per class (class code, number of assets, amount). Never an asset's own figures. The version is the send number, so a run sent again replaces the earlier one. Reporting does not use it yet.
- **Screens**: "Asset reports" (menu) shows the register and the year's depreciation with a download button each. Plain markup tables (MudTail has no table with totals rows yet), the same download link as Payroll.
- Excel files have numbers as numbers and no formulas; a small writer inside the module, no library.
- Tests: 54 unit, 22 integration, 25 Admin.

## FA5: replay and the Suite walk

- **Replay** `POST /api/erp-fixedassets/replay/{company}` (permission `erp-fixedassets.replay`, not allowed while impersonating): sends `erp-fixedassets.depreciation-posted.v1` again for every run Finance booked, built from the stored run by the same code as the booking, with the run's send number as version. A module that already holds that version ignores it, so it is safe to run twice. A run not booked (calculated, approved, refused) sent no such event and sends none. `posting-requested.v1` is not replayed (Finance would answer an `already-posted` refusal that this module would read as an answer about the run). Disposals send no event for Reporting, so none is replayed. No module reads `depreciation-posted` yet: Reporting's dashboard does not show fixed assets.
- **Walked in the Suite** (2026-12-23, tenant `acme`, company HQ): see the Suite README. Class VEH (straight line, 60 months) and IT (24 months); van A-001 60,000 in service 2026-10-01, laptop A-002 24,000 from 2026-11-01. Runs for October (1,000: only the van, its first month), November (2,000) and December (2,000) calculated by the admin, **the admin's own approval refused** (409), approved by the second user, sent and booked (JV-2026-000017/18/19), each entry 5104 debit / 1202 credit per class. The van sold on 2026-12-20 for 50,000: preview and entry agree (accumulated 3,000, book value 57,000, loss 7,000; entry 1202 debit 3,000, 1201 credit 60,000, 1102 debit 50,000, 5199 debit 7,000, JV-2026-000020). The register at December holds the laptop only (22,000); at November both (58,000 and 23,000); depreciation 2026 totals 5,000 (October 0/1,000, November and December 1,000/1,000); dashboard five tiles agree; Excel export works for both users; Arabic page renders.
- **Posting rules the accountant adds** (account numbers are the starter chart's): `asset-depreciation`: `depreciation-expense` debit 5104, `accumulated-depreciation` credit 1202. `asset-disposal`: the same two, `asset-cost` debit 1201, `disposal-proceeds` debit 1102, `loss-on-disposal` debit 5199, `gain-on-disposal` credit 4102.
- Tests: 54 unit, 23 integration, 25 Admin.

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
