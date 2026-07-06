# BUILD PROMPT — "Estaleiro": Construction Work-Plan Studio for Portuguese Public-Works Tenders

> **How to use this prompt:** feed this entire document to your coding agent (e.g. Claude Code) at the repository root (`C:\dev\localhost\estaleiro`) and build phase by phase (see §12). Do not skip §5 (domain conventions) and §10 (algorithm specs) — they encode validated, real-world behaviour extracted from actual client files and Portuguese law. Where a decision point is marked `⚠ DECIDE`, ask the product owner before implementing.
>
> **Hosting decisions are FIXED:** Supabase (Auth + Postgres + Storage), Render (backend API, Docker), Cloudflare Workers static assets (frontend). The app must run fully locally for development/testing and deploy to production purely by setting environment variables — no code changes between environments. See §6.1.

---

## 1. Role and mission

You are a senior full-stack engineering team building, from scratch, a production-quality web application for a Portuguese construction company (empreiteiro) that bids on public-works tenders. The app — **Estaleiro** — automates the production and lifecycle management of the **plano de trabalhos** (work schedule) and its companion deliverables required by Portuguese public-procurement law (CCP), replacing a manual Microsoft Project workflow.

The one-sentence product: **import a bill of quantities, apply chapter-level target durations, and generate a fully linked, critical-path-computed, resource-loaded, cost-loaded schedule — exportable as MS Project files and tender-ready PDF packs — then manage every legally mandated revision of that plan through the life of the contract.**

Quality bar: best coding practices, SOLID principles, Clean Architecture, comprehensive automated tests. This is a professional tool whose outputs are submitted to public juries — correctness and MS Project compatibility are hard requirements, verified by automated round-trip tests, not by hope.

## 2. Business context

Portuguese public-works tenders require bidders to submit, with their proposal (CCP art. 57.º/2): a **unit-price list (LPU)**, a **plano de trabalhos** (art. 361.º) and a **cronograma financeiro**. Today the client produces these manually in Microsoft Project for every tender:

1. The budget/BOQ structure (chapters → sub-chapters → articles, ~1,000–1,500 line items) is imported or retyped into MS Project as a WBS.
2. A chapter-level duration plan (often a "PT tipo" issued with the tender, e.g. "DEMOLIÇÕES 30d, ARQUITECTURA 75d, total 90 dias corridos") must be respected.
3. Durations are distributed to every leaf task; predecessor/successor links (FS/SS+lag) are created; the total must equal the contractual prazo in continuous calendar days.
4. Critical tasks must be identified and formatted (the client explicitly requests this).
5. Labour/equipment teams are assigned per task; financial schedule derived from prices.
6. During execution the plan is revised repeatedly: adjustment to the consignação date ("RevConsig"), erros e omissões (E&O), trabalhos complementares (TM), prorrogações — each revision re-submitted for owner approval.

A working reference implementation of steps 1–4 already exists as Python scripts (MPXJ-based) from a prior engagement, including a validated schedule-distribution algorithm and an MS Project-parity verification harness. Its logic is specified in §10 and must be ported to the C# domain layer.

**Real client request that triggered this product** (translate to features, verbatim from the client): *"Ajustar as tarefas de cada capítulo à duração indicada para o respetivo capítulo; Definir as relações de sucessoras, predecessoras entre as tarefas; Identificar e configurar as tarefas críticas do planeamento."*

## 3. Domain glossary (Portuguese terms are first-class; UI is pt-PT)

| Term | Meaning |
|---|---|
| Empreitada / obra | Construction works contract / the works |
| Dono da obra | Contracting authority (owner) |
| Empreiteiro | Contractor (our user) |
| Concurso público | Public tender; identified by a reference like "058/25" |
| Mapa de quantidades (MQT/BOQ) | Bill of quantities: chapters → articles with unit, quantity |
| Espécie de trabalho | Work type/species — the unit of art. 361.º planning |
| LPU | Lista de preços unitários — unit-price list |
| Capítulo | Chapter (top WBS level: DEMOLIÇÕES, ARQUITECTURA, AVAC…) |
| Artigo (Art.) | BOQ article code, e.g. "4.3.1.1.1" |
| Plano de trabalhos | The work schedule (Gantt) — art. 361.º CCP |
| Cronograma financeiro | Financial schedule: value per payment period, split by price-revision formula (art. 57.º/2/c) |
| Plano de mão de obra / equipamento | Labour / equipment plans (histograms) — the "meios" of art. 361.º |
| Dias corridos | Continuous calendar days (incl. weekends/holidays) — the standard prazo convention (art. 471.º) |
| Dias úteis | Working days |
| Prazo de execução | Global contractual deadline; prazos parciais = partial deadlines per work type |
| Consignação | Site handover — start of the execution clock (art. 359.º/362.º); plan zero-date = max(consignação, PSS approval) |
| PSS | Plano de segurança e saúde (health & safety plan) |
| RevConsig | Plan adjustment to the final consignação (art. 361.º/3-7) |
| E&O | Erros e omissões — errors/omissions claims (arts. 50.º, 378.º) |
| Trabalhos complementares (TM) | Additional works / change orders (arts. 370.º–374.º), capped at 50% of contract price |
| Auto de medição | Monthly measurement record → invoicing basis (arts. 387.º–388.º) |
| Receção provisória | Provisional acceptance at completion (arts. 394.º–395.º) |
| Rendimento | Production rate (e.g. m²/day per crew) |
| Equipa tipo | Standard crew template (e.g. 1 oficial + 2 serventes + 1 grua) |
| Curva S | Cumulative planned-value S-curve |
| Caminho crítico | Critical path; tarefas críticas = critical tasks |

## 4. Personas and core journeys

- **P1 Orçamentista / técnico de propostas (tender phase, primary):** imports BOQ, sets chapter durations from the tender's PT tipo, generates the linked schedule, tunes it, validates compliance, exports the proposal pack (MPP/XML + PDF). KPI: minutes per tender, zero exclusions for formal defects.
- **P2 Diretor de obra / planeamento (execution phase):** performs RevConsig, monthly progress updates, plan revisions for E&O/TM, tracks critical path drift and statutory timers.
- **P3 Administrador:** users, roles, company data, templates, licenses.

Journey J1 (MVP core): *New tender → import BOQ Excel/MPP → chapter windows (manual or from template) → auto-distribute durations & links → review Gantt, adjust → critical path on → validate → export XML/MPP + PDF.* Target: under 30 minutes for a 1,500-task plan.

## 5. House conventions — extracted forensically from real client files (MUST be reproduced)

These were measured on the client's reference plan (1,383 tasks, FLUP 2 – Univ. Porto contract, "RevConsig E&O + TM" revision) and a second tender pair (058/25: base budget MPP + PT tipo MPP). They are the *de facto* client standard; encode them as the default "house style" profile (profiles must be configurable):

**Calendar & durations**
- Default calendar: 7-day week, 08:00–12:00 + 13:00–17:00 (8h/day), **zero exceptions** → plain `d` durations behave as dias corridos. No elapsed durations (`edays`) used anywhere.
- Duration stats to respect in generators: min 1d (half-days allowed), modal values 7/10/30/90d; long procurement windows up to ~300d.
- Dual accounting: custom field `Duration1` aliased "Trabalho em Dias Úteis" carries the working-days equivalent of every task (e.g. project 658d corridos ↔ 482.53d úteis).

**WBS**
- ID 0 project summary → L1: start milestone (`ADJUDICAÇÃO | CONSIGNAÇÃO DA EMPREITADA`, 0d), one wrapper summary `INÍCIO DA EMPREITADA` containing all chapters, end milestone (`CONCLUSÃO DA EMPREITADA`, 0d). (The 058/25 variant additionally uses chapter-end milestones FF-linked to each chapter — support both.)
- Chapters are UPPERCASE specialty names, **not numbered in the Name field**; article codes live in a custom text field aliased **"Art."** (e.g. Text6 = "4.3.1.1.1"). Outline depth up to 7.
- Leaf names are full BOQ descriptions ("Fornecimento e execução de…").

**Links**
- Reference file: 1,387 links; **FS 64%, SS 35%, FF <1%, SF 0**; 7.7% carry lag (typical 1/7/10/15/30d). Links are leaf-to-leaf (client example has none on summaries; the 058/25 tipo style puts chapter links on summaries — engine must support both, see §10.2).
- **End-milestone convention:** the CONCLUSÃO milestone's only predecessor is the consignação milestone with `SS + <prazo>d` lag (e.g. `1SS+658d`) — the end is pinned to the contractual prazo, not driven by the last activity. Reproduce this on export.

**Critical path**
- Meaningful CPM data: ~2% of tasks critical (TotalSlack ≤ 0), median slack ~100d. Critical tasks must be computed, flagged (`Critical`), and rendered red in Gantt and PDF.

**Resources**
- Work resources with **zero cost**, used for team loading not costing. `Group` field classifies: `MO` (labour), `EQ` (equipment), `MAT`. Naming: UPPERCASE, trade + chapter suffix (" PEDREIRO - BETÃO ARMADO", " GRUA TORRE - BETÃO ARMADO") — dedicated crews per specialty. MaxUnits = crew multiples (200%, 600%…).
- **Every leaf task has assignments**, typically a 3-resource team (2×MO + 1×EQ). Assignments at task level, never at chapter level.

**Custom fields (aliases in use)**
- Text1 "Quantidade" (PT-formatted, "1,00"), Text2 "Unid." (un/m2/ml/m/m3/kg), Text3 "Rendimento Calculado", Text6 "Art.", Text7 "Rendimento Equipa / Dia", Text14 "Rendimento Calculado / Dia", Number1 "Dur.Calc.", Number2 "Rend.Calc.", Duration1 "Trabalho em Dias Úteis", Duration2/3 "Dia Início/Fim" (day-index from project start). Reserve aliases seen but empty: "N.º Equipas", "Frentes de trabalhos", "Possíveis Subempreiteiro/Fornecedor", "Localização".
- These map 1:1 to first-class model fields in Estaleiro (quantity, unit, article code, rendimento, crews) and are written back as aliased custom fields on export so the client's MS Project views keep working.

**Revisions (observed practice)**
- A "RevConsig E&O + TM" revision is a **re-issued forward plan**: no baselines saved in-file, no actuals; consignação milestone pinned with a Start-No-Earlier-Than constraint at the real consignação date; extra works merged into existing specialty chapters; global duration extended (540d → 658d). Estaleiro must do better (proper immutable revisions & baselines, §7.M9) while still exporting files that look like this.

## 6. Tech stack — pinned as of July 2026 (verified versions, licenses & hosting facts)

**Backend (deployed on Render, runs locally with `dotnet run`)**
- **.NET 10 (LTS, supported to Nov 2028), C# 14**, ASP.NET Core **minimal APIs** (+ built-in OpenAPI 3.1), `net10.0` everywhere. Do NOT target .NET 8/9 (EOL Nov 2026). Kestrel must bind `0.0.0.0:$PORT` (Render injects `PORT`).
- **EF Core 10.0.x + Npgsql** against **Supabase Postgres 17**. Critical connectivity facts (verified):
  - Render has **no outbound IPv6**; Supabase direct connections (`db.<ref>.supabase.co:5432`) are IPv6-only. Therefore the API MUST use the **Supavisor session pooler**: `Host=aws-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=…;SSL Mode=Require;Maximum Pool Size=10` (session mode supports the prepared statements Npgsql relies on; keep pool size modest — Supavisor client connections are plan-limited).
  - Never use the transaction pooler (port 6543) with EF Core; if ever unavoidable, set `No Reset On Close=true;Max Auto Prepare=0`.
  - EF migrations also run over the session pooler (CI/Render are IPv4-only). Locally they run against the Supabase CLI's Postgres directly.
  - The connection string is just an env var — the SAME code runs locally against `127.0.0.1:54322` (see §6.1).
- **Supabase Auth** (see §6.1 for wiring): frontend logs in with `supabase-js`; the API is a pure JWT resource server (`Microsoft.AspNetCore.Authentication.JwtBearer`) validating **asymmetric ES256** tokens via JWKS. No password handling, no identity tables in the API.
- **Supabase Storage** for ALL generated artifacts (PDF/XML/MPP exports, import uploads): **Render's filesystem is ephemeral** — never persist files locally. Private buckets (`exports`, `imports`); the API uploads with the `service_role` key (server-side env var only, NEVER shipped to the browser) and hands out short-lived signed URLs (`createSignedUrl(path, expiresInSeconds)`).
- **MPXJ.Net 16.1.0** (NuGet, free/BSD-style): READS `.mpp` (all versions) and WRITES MSPDI XML in pure .NET (IKVM-translated — expect large assemblies and slow cold start; isolate behind a port, warm up at startup, run imports/exports as background jobs).
- **Aspose.Tasks for .NET 26.5.0** — the only library that writes real binary `.mpp` (`SaveFileFormat.Mpp`). Commercial: Developer Small Business **$799** / Developer OEM **$2,397**. Evaluation mode blocks MPP save entirely. `⚠ DECIDE`: buy it, or ship MSPDI XML (opens natively in MS Project; user does Save As → .mpp) with the free MPXJ.Net writer. Architecture MUST make this a swappable adapter (§9).
- **QuestPDF 2026.2.x** (Community license: free < $1M annual revenue) for PDF rendering; SkiaSharp underneath if low-level drawing is needed for Gantt pagination.
- **ClosedXML 0.105.x** (MIT) for Excel import/export. Do NOT use EPPlus (Polyform Noncommercial since v5). NPOI only if legacy `.xls` needed.
- **FluentValidation**, **Serilog**, **xunit.v3 3.2.x**, **Testcontainers 4.12.x** (PostgreSQL, for integration tests independent of Supabase), **Microsoft.Playwright 1.61.x** (E2E).

**Frontend (deployed on Cloudflare Workers static assets, runs locally with `vite dev`)**
- **React 19.2.x + TypeScript 6.0.x + Vite 8.1.x** (Rolldown). (TS 7 native is RC — do not adopt until GA.)
- **@supabase/supabase-js** for **auth only** (sign-in/out, session, token refresh) — the frontend NEVER queries the database or storage directly; every data call goes to the Estaleiro API with `Authorization: Bearer <access_token>`.
- **TanStack Query 5.x** (server state) + **TanStack Router 1.x** (routing). Zustand or plain context for the little client state left.
- **Gantt component** `⚠ DECIDE` by license eligibility:
  - **Syncfusion ej2-react-gantt** — best capability/price IF the client qualifies for the free Community License (< $1M revenue AND ≤ 5 devs AND ≤ 10 employees). Has WBS tree, drag dependency editing, **critical path**, baselines, resource view, virtual scrolling 10k+ rows.
  - Else **Bryntum Gantt** (Small Team $940/dev, min 3 = $2,820) — the most capable.
  - Budget fallback: **SVAR React Gantt** (core MIT; PRO $749–$1,899 adds critical path/baselines).
  - Do NOT use frappe-gantt / gantt-task-react (no critical path, no virtualization — unusable at 1,500 rows).
- i18n: **pt-PT primary**, en fallback (i18next). Dates dd/MM/yyyy, decimal comma, € formatting. MS Project PT link notation in UI/PDF: FS shown as plain ID, SS = "II", FF = "CC", SF = "IC", lag "+15 d".

**Auth (FIXED: Supabase Auth)**
- Supabase uses **asymmetric JWT signing keys (ES256 default)**; the legacy HS256 shared secret is deprecated — if the project still has it, migrate (Dashboard → JWT Signing Keys → Migrate → Rotate).
- API validation: `Authority = https://<project-ref>.supabase.co/auth/v1` (OIDC discovery is served at `/.well-known/openid-configuration`; JWKS at `/.well-known/jwks.json`). **Pin `ValidIssuer` explicitly** (known discovery quirk with custom domains) and set `ValidAudience = "authenticated"`. Locally the issuer is `http://127.0.0.1:54321/auth/v1` — both come from the same env var.
- Roles (Admin / Planner / Viewer): stored in `app_metadata` via a **Custom Access Token Auth Hook** (Postgres function `public.custom_access_token_hook`); the API maps the claim to ASP.NET roles in a claims transformer. NEVER read authorization data from `user_metadata` (user-editable).
- Because the `anon` key is public and we don't use PostgREST: **disable the Data API** in Supabase (Settings → Data API → off) and keep **RLS enabled with zero policies (deny-all)** on every table as defense in depth.

## 6.1 Environments, configuration & deployment (FIXED architecture)

```
┌─────────────────────┐        ┌──────────────────────────┐
│ Cloudflare Workers  │  HTTPS │ Render (Frankfurt)       │
│ (static assets)     │───────▶│ Docker: ASP.NET Core API │
│ React SPA           │  CORS  │ + in-process job worker  │
└─────────┬───────────┘        └────────┬─────────────────┘
          │ supabase-js (auth only)     │ Npgsql (session pooler, IPv4)
          ▼                             │ Storage REST (service_role)
┌─────────────────────────────────────┐ │ JWKS fetch (ES256 validation)
│ Supabase (EU region)                │◀┘
│ Auth (GoTrue) · Postgres 17 · Storage│
└─────────────────────────────────────┘
```

**Repository layout (monorepo at `C:\dev\localhost\estaleiro`):**
```
estaleiro/
  api/                          # .NET solution
    Estaleiro.sln
    src/
      Estaleiro.Domain/         # pure C# — scheduling engine, model, CCP validation
      Estaleiro.Application/    # use cases + ports
      Estaleiro.Infrastructure/ # EF Core (Supabase PG), MPXJ.Net, Aspose (opt), QuestPDF, ClosedXML, Supabase Storage adapter
      Estaleiro.Api/            # minimal APIs, JwtBearer(Supabase), composition root, /health
    tests/
      Estaleiro.Domain.Tests/
      Estaleiro.Application.Tests/
      Estaleiro.Infrastructure.Tests/   # Testcontainers PG + MSPDI round-trip harness
      Estaleiro.E2E/                    # Playwright
    Dockerfile                  # multi-stage: sdk:10.0 build → aspnet:10.0 runtime, binds 0.0.0.0:$PORT
  web/                          # React 19 + Vite 8 + TS
    src/ … (feature folders: auth/, tenders/, plan/, gantt/, exports/, admin/)
    wrangler.jsonc              # Workers static assets config
    .dev.vars.example
  supabase/                     # Supabase CLI project (`supabase init`)
    config.toml                 # local stack config ([auth] jwt_algorithm = "ES256")
    migrations/                 # SQL owned by Supabase CLI: RLS deny-all, auth hook fn, storage buckets
    seed.sql
  infra/
    render.yaml                 # Render Blueprint (API service)
  docs/
    APP_PROMPT.md               # this file
    adr/                        # architecture decision records (one per ⚠ DECIDE)
  .github/workflows/ci.yml     # build + test + lint gate (deploys are platform-triggered)
  .env.example                  # documented env matrix (values for local dev)
  README.md                     # run-local + deploy runbooks
```
**Schema ownership:** EF Core migrations own the application schema (`public.*` app tables). The `supabase/migrations` SQL owns only Supabase-side objects: RLS enable/deny-all statements, the custom access token hook function, storage buckets. Document this split in the README; never let both touch the same object.

**Local development (must work fully offline except npm/nuget):**
1. `supabase start` — Docker stack: API gateway/auth/storage on `http://127.0.0.1:54321`, Postgres on `127.0.0.1:54322`, Studio on `54323`, Inbucket (captures auth emails) on `54324`. Local JWT issuer `http://127.0.0.1:54321/auth/v1`, JWKS at `…/auth/v1/.well-known/jwks.json` — CLI ≥ 2.71.1 signs with ES256 locally, so **token validation code is identical to prod**. Get local anon/service keys from `supabase status`.
2. `cd api && dotnet run --project src/Estaleiro.Api` — reads `appsettings.Development.json` + user-secrets/`.env` pointing at 54321/54322.
3. `cd web && npm run dev` — Vite dev server with `.env.local` (`VITE_*` → local Supabase + `http://localhost:5000`).
4. `supabase db reset` applies `supabase/migrations` + `seed.sql`; `dotnet ef database update` applies app migrations. One `make dev` / `scripts/dev.ps1` orchestrates all of it.

**Environment variable matrix (same names everywhere; ASP.NET `__` convention):**

| Variable | Local value | Production (where set) |
|---|---|---|
| `ConnectionStrings__Default` | `Host=127.0.0.1;Port=54322;Database=postgres;Username=postgres;Password=postgres` | Session-pooler string (Render, `sync:false`) |
| `Supabase__Url` | `http://127.0.0.1:54321` | `https://<ref>.supabase.co` (Render) |
| `Supabase__Issuer` | `http://127.0.0.1:54321/auth/v1` | `https://<ref>.supabase.co/auth/v1` (Render) |
| `Supabase__Audience` | `authenticated` | `authenticated` (Render) |
| `Supabase__ServiceRoleKey` | from `supabase status` | Supabase dashboard key (Render, `sync:false`) |
| `Supabase__ExportsBucket` | `exports` | `exports` (Render) |
| `Cors__AllowedOrigins__0` | `http://localhost:5173` | `https://app.<domain>` (Render) |
| `ASPNETCORE_ENVIRONMENT` | `Development` | `Production` (Render) |
| `PORT` | `5000` | injected by Render |
| `VITE_SUPABASE_URL` | `http://127.0.0.1:54321` | prod URL (Cloudflare build var) |
| `VITE_SUPABASE_ANON_KEY` | from `supabase status` | prod anon key (Cloudflare build var) |
| `VITE_API_URL` | `http://localhost:5000` | `https://api.<domain>` / Render URL (Cloudflare build var) |

Commit `.env.example`, `web/.dev.vars.example`, and never any real secret. `service_role` key exists ONLY on Render.

**Render (API) — `infra/render.yaml` (verified Blueprint syntax):**
```yaml
services:
  - type: web
    name: estaleiro-api
    runtime: docker                # .NET has no native runtime on Render — Docker required
    region: frankfurt              # EU / GDPR; must match Supabase EU region choice
    plan: standard                 # 2 GB RAM / 1 CPU — minimum for MPXJ.Net (IKVM); paid ⇒ always-on
    dockerfilePath: ./api/Dockerfile
    dockerContext: ./api
    healthCheckPath: /health
    autoDeployTrigger: checksPass  # deploy on push to main only after CI is green
    envVars:
      - key: ASPNETCORE_ENVIRONMENT
        value: Production
      - key: ConnectionStrings__Default
        sync: false                # secrets prompted at Blueprint creation, managed in dashboard
      - key: Supabase__Url
        sync: false
      - key: Supabase__Issuer
        sync: false
      - key: Supabase__Audience
        value: authenticated
      - key: Supabase__ServiceRoleKey
        sync: false
      - key: Cors__AllowedOrigins__0
        sync: false
```
Render facts to respect: free tier spins down after 15 min (kills timers) — do not use it; filesystem is ephemeral (artifacts → Supabase Storage); background jobs run as an **in-process `IHostedService`** on the always-on paid instance at MVP (a separate `type: worker` service doubles cost — defer; `type: cron` is available for daily statutory-timer digests at ~$1/mo if needed).

**Cloudflare (web) — Workers static assets, NOT Pages** (Cloudflare's stated direction for new projects; Pages is maintenance-only). `web/wrangler.jsonc`:
```jsonc
{
  "name": "estaleiro-web",
  "compatibility_date": "2026-07-06",
  "assets": {
    "directory": "./dist",
    "not_found_handling": "single-page-application"   // SPA fallback — canonical mechanism
  }
  // Optional later: same-origin API proxy to kill CORS —
  // add a worker "main" forwarding /api/* to the Render origin
  // with "run_worker_first": ["/api/*"] (each proxied call = 1 Worker invocation; 100k/day free).
}
```
Deploy via **Workers Builds** Git integration: root directory `web/`, build command `npm run build`, deploy `npx wrangler deploy`; push to `main` = production, other branches produce preview versions with URLs on the PR. `VITE_*` vars are set in Workers Builds "Build variables and secrets" (they are build-time inlined by Vite). Custom domain (`app.<domain>`) via Domains & Routes (zone must be on Cloudflare). Static asset requests are free/unlimited; free build quota (3,000 min/mo) is ample.

**CORS:** start with plain CORS on the API (`Cors__AllowedOrigins`, exact origins, credentials not needed — bearer tokens). The Worker proxy option above is an optional later hardening (`⚠ DECIDE` when a custom domain exists).

**CI/CD:** GitHub Actions `ci.yml` = restore/build/test (Domain golden tests + round-trip harness + Testcontainers) + web lint/typecheck/build on every PR. Deploys are platform-native: Render `autoDeployTrigger: checksPass` and Cloudflare Workers Builds on `main`. No deploy secrets in GitHub.

**Supabase project setup (document as a runbook in README):** EU region; migrate to ES256 signing keys if on legacy; disable Data API; create private buckets `exports`/`imports`; apply `supabase/migrations` (`supabase db push`); configure Auth providers (email/password at minimum; magic link optional; Site URL + redirect URLs for local `http://localhost:5173` and prod `https://app.<domain>`); create the custom access token hook and register it under Auth Hooks. `⚠ DECIDE`: Supabase plan — Free tier has no PITR and pauses inactive projects; Pro ($25/mo) recommended for production backups.

## 7. Functional requirements by module

IDs are stable; every FR gets automated test coverage. MoSCoW per phase in §12.

### M1 — Tenders & projects
- FR-1.1 CRUD tender/obra: reference (e.g. "058/25"), title, dono da obra, municipality (drives holiday calendar), prazo de execução (days, corridos|úteis), contract price, dates (proposal deadline, adjudicação, consignação, PSS approval), status (proposta / adjudicada / em execução / concluída).
- FR-1.2 Plan zero-date rule: execution start = max(consignação, PSS approval notification) (art. 362.º); consignação default deadline = 30 days after contract (art. 359.º) with alerts.
- FR-1.3 Dashboard: tenders by status, upcoming statutory deadlines, critical-path health of active obras.

### M2 — Import & templates
- FR-2.1 Import BOQ from Excel (mapa de quantidades): configurable column mapping (chapter/article/description/unit/qty/unit price), preview, hierarchical parse of article codes ("4.3.1.1.1" → tree). Round-trip tolerant of merged cells and repeated headers.
- FR-2.2 Import existing `.mpp` (via MPXJ.Net) and MSPDI XML: tasks, hierarchy, durations, links, calendars, resources, custom fields per §5 aliases; report anything dropped. This is how the client's historical plans become templates. Uploads land in the `imports` bucket; parsing runs as a background job with progress.
- FR-2.3 Import LPU (Excel) and merge prices onto BOQ articles by article code.
- FR-2.4 Chapter-duration template ("PT tipo") extraction: given a chapter-level MPP/XML (like the tender-issued PT tipo), extract chapter names, durations, inter-chapter links (type + lag) into a reusable **DurationTemplate**; fuzzy-match template chapters to BOQ chapters by name (show match confidence, manual fix-up UI).
- FR-2.5 Plan template library: save any plan as template; clone-and-rescale to a new tender (rescale durations to a new global prazo proportionally, remap articles).

### M3 — WBS & schedule editing
- FR-3.1 Gantt editor (virtualized, 2,000+ rows): tree grid columns (ID, Art., Name, Qty, Unit, Duration, Start, Finish, Predecessors in PT notation, Resources) + timeline; inline edit; undo/redo; keyboard-first.
- FR-3.2 Chapter windows: set per-chapter start offset + duration (manually or from DurationTemplate); windows validated against global prazo.
- FR-3.3 Auto-distribution: run the §10.1 algorithm per chapter (or whole plan); parameters editable (stretch factors, min duration, weight source: leaf-count | BOQ value | qty×rendimento); **manual pins survive re-runs** (locked tasks/links are never overwritten; re-distribution works around them).
- FR-3.4 Link editing: create/edit FS/SS/FF/SF with ±lag (working or elapsed); bulk-chain selected siblings; circular-dependency prevention with a clear error path display.
- FR-3.5 Calendars: default 7-day house calendar (§5); alternative 5-day + PT national & municipal holidays (built-in dataset, editable); per-task calendar override; calendar exceptions exported to MSPDI faithfully.
- FR-3.6 Milestones: auto-managed consignação start milestone, end milestone pinned `SS+prazo` (§5), optional chapter-end FF milestones; receção provisória & garantia (2/5/10y, art. 397.º) milestone generation.

### M4 — Scheduling engine (the heart — pure domain code, §10.2)
- FR-4.1 Deterministic forward pass MS Project-parity scheduling (dates never shift when the exported file is opened/recalculated in MS Project — verified by harness, §10.3).
- FR-4.2 Backward pass → TotalSlack/FreeSlack per task; **critical = TotalSlack ≤ threshold (default 0)**; critical flag exposed on API, Gantt (red), PDF, and exported files.
- FR-4.3 Constraints: ASAP (default), SNET (used for consignação pinning); reject/flag others on import but preserve them.
- FR-4.4 Recalculation < 200 ms for 2,000 tasks (in-memory, incremental where possible); property-based tests for engine invariants.
- FR-4.5 Validation rules (blocking or warning): plan end == contractual prazo; every chapter inside its window; no orphan leaf (no pred AND no succ, except anchored first-children); no negative slack unless explicitly accepted; all BOQ articles scheduled.

### M5 — Resources (mão de obra & equipamento)
- FR-5.1 Resource catalogue: MO/EQ/MAT groups, house naming convention (§5), MaxUnits crew multiples, optional hourly cost.
- FR-5.2 Equipa-tipo (crew templates) per espécie/chapter: assigning a template to a chapter assigns the team to its leaf tasks (client pattern: ~3 resources per leaf).
- FR-5.3 Rendimento engine: duration = quantity ÷ (rate × crews); inverse solve ("to fit this chapter in 30d, DEMOLIÇÕES needs 2.4 crews → suggest 3"); rendimento library per work type; write rendimento fields to the §5 custom-field aliases on export.
- FR-5.4 Histograms: monthly (and weekly) stacked labour & equipment histograms per trade → the **plano de mão de obra** and **plano de equipamento** outputs; over-allocation warnings.

### M6 — Money (cost-loaded schedule)
- FR-6.1 Task value = Σ allocated BOQ article values (default 1:1 article↔task; support n:m with % splits).
- FR-6.2 **Cronograma financeiro** (art. 57.º/2/c): monthly + cumulative value table, % of contract price, **subdivided by price-revision formula component** (tag chapters/articles with formula id per DL 6/2004); linear or curve-shaped intra-task value spread.
- FR-6.3 Curva S: planned value curve (later: vs actual); rendered in-app and in PDF.
- FR-6.4 Consistency invariants (blocking): Σ cronograma == contract price; each month's value == value of work scheduled that month; Σ chapter == chapter budget total.

### M7 — CCP compliance validator ("green ticks" panel)
- FR-7.1 Proposal-pack completeness per art. 57.º/2: LPU + plano de trabalhos + cronograma financeiro present and coherent.
- FR-7.2 Art. 361.º checks: sequence + prazos parciais defined for every espécie; meios (MO/EQ) specified on every leaf; plan ≤ prazo de execução.
- FR-7.3 Statutory timers engine (dias corridos per art. 471.º, with the roll-to-next-útil rule for act deadlines): E&O proposal-phase window (first ⅓ of proposal period, art. 50.º), 60-day post-consignação E&O claim window (art. 378.º/4), 5-day owner approval with silence-as-acceptance for adjusted plans (art. 361.º/5), 15+15-day TM price negotiation (art. 373.º), TM 50% cumulative cap (art. 370.º/4), delay-penalty calculator (art. 403.º: 1‰/day of initial price, contract may double; half for prazos parciais).
- FR-7.4 Schedule health check (DCMA-14 subset): missing preds/succs, negative float, excessive lags/leads, hard constraints, dangling logic, high-duration outliers → 0–100 score shown before export.

### M8 — Exports (the deliverable pack)
- FR-8.1 **MSPDI XML export, always available (free path)**: full fidelity (WBS, durations, calendars incl. exceptions, links, milestones pinned per §5, resources, assignments, custom-field aliases per §5, critical/slack data optional). MUST pass the §10.3 round-trip harness. Artifacts stored in the `exports` bucket; download via signed URL.
- FR-8.2 **Real `.mpp` export** behind `IProjectFileWriter` port: Aspose adapter if licensed (`⚠ DECIDE`); otherwise UI offers the XML + one-page instruction ("Open in MS Project → Save As .mpp").
- FR-8.3 **Tender PDF pack** (QuestPDF, A3/A2 landscape, paginated): cover page (tender ref, obra, empreiteiro, date), chapter-summary Gantt page, full detailed Gantt (table: ID, Art., Name, Dur, Start, Finish, Predecessors in PT notation + timeline bars; summary bars black brackets, tasks blue, **critical red**, milestones diamonds; weekly/monthly time scale; page x/y footers), cronograma financeiro table + curva S, labour & equipment histograms. Branding (logo) configurable.
- FR-8.4 Excel export: task table, cronograma financeiro, histograms (ClosedXML).
- FR-8.5 Export profiles: "house style" (client conventions §5) vs "058/25 tipo style" (chapter-level links on summaries + chapter-end milestones) — selectable per export.
- FR-8.6 Exports run as background jobs (in-process worker): job status endpoint + SSE progress; artifacts retained with retention policy (e.g. 90 days) in Supabase Storage.

### M9 — Revisions, baselines, approvals (execution phase)
- FR-9.1 Immutable plan revisions with cause codes: `Proposta`, `Contratual`, `RevConsig` (art. 361.º/3-7), `E&O` (art. 378.º), `TrabalhosComplementares` (arts. 370.º–374.º), `Prorrogação`, `Reprogramação`. Each revision is a full snapshot; current plan = head.
- FR-9.2 RevConsig invariant validator: same contract price, same global end date, prazos parciais changed only as strictly necessary (report the diff); all-or-nothing approval; 5-day approval timer with silence-as-acceptance; must complete before consignação concludes.
- FR-9.3 TM change orders: written order record + design docs attachment (Supabase Storage); inject new tasks/chapters; proportional prazo extension computation (art. 374.º); running total vs 50% cap; trabalhos a menos (negative) supported.
- FR-9.4 E&O register: proposal-phase list (art. 50.º) and execution-phase claims (art. 378.º) with the 60-day/30-day timers and 50% cost-share exposure computation; accepted E&O propagate into a new revision.
- FR-9.5 Baseline diff view: per-task date/duration/value deltas between any two revisions; Gantt baseline bars.

### M10 — Progress & monthly updates (execution phase, v2)
- FR-10.1 Auto de medição entry (or Excel import): measured quantity per article per month → % complete per task; data date; reschedule remaining work.
- FR-10.2 Progress Gantt vs baseline; drop-line at data date; updated curva S actual vs planned; light EVM (PV/EV/AC, SPI/CPI, desvios).
- FR-10.3 Monthly report PDF for fiscalização.

### M11 — Collaboration (v2)
- FR-11.1 Read-only share links (tokenized) of the live Gantt for dono da obra/fiscalização; comments pinned to tasks; change notifications; full audit trail (who/what/when on every mutation).

**Out of scope (anti-features):** 4D BIM, mobile site photo/defect capture, full EVM bureaucracy, generic work-management boards.

## 8. Non-functional requirements
- NFR-1 Performance: CPM recalc < 200 ms @ 2,000 tasks; Gantt 60 fps scroll (virtualized); import 1,500-row BOQ < 5 s; exports < 15 s (background job, SSE progress).
- NFR-2 Correctness: §10.3 harness green on every CI run; engine code coverage ≥ 90%; no silent data loss on import (always report dropped fields).
- NFR-3 i18n pt-PT first; all user-facing strings translated; PDF/exports in pt-PT.
- NFR-4 Security: Supabase Auth JWT (ES256/JWKS) on every endpoint; role-based authorization; `service_role` key server-side only; Supabase Data API disabled + RLS deny-all; OWASP ASVS L1 minimum; strict CORS allowlist; HTTPS only; signed URLs short-lived (≤ 1h).
- NFR-5 Auditability: append-only audit log; revisions immutable (legal evidence for multas/claims per art. 403.º).
- NFR-6 GDPR: minimal personal data (users only); Supabase project + Render service both in EU (Frankfurt / eu-central); export/delete user data.
- NFR-7 Durability: Supabase managed backups (Pro plan: PITR `⚠ DECIDE`); artifacts reproducible from DB (files are cache, DB is truth).
- NFR-8 Observability: structured logs (Serilog → stdout for Render log streams), `/health` endpoint (used by Render health checks), OpenTelemetry traces/metrics.
- NFR-9 Environment parity: zero code differences between local and prod — configuration exclusively via the §6.1 env matrix; a fresh clone reaches a running local stack with `supabase start` + two commands.

## 9. Architecture (Clean Architecture, SOLID made concrete)

Solution layout: see the repository tree in §6.1 (`api/src/Estaleiro.{Domain,Application,Infrastructure,Api}` + `api/tests/*`).

**SOLID, concretely:**
- **S**: one use case per class (e.g. `DistributeChapterDurations`, `ExportTenderPack`); Gantt PDF layout separate from data assembly; scheduling engine knows nothing about persistence, files, or Supabase.
- **O**: distribution strategies (`IDurationWeightStrategy`: leaf-count | value | rendimento) and export profiles (§7 FR-8.5) are pluggable without touching the engine.
- **L**: `MspdiWriter` and `AsposeMppWriter` are interchangeable behind `IProjectFileWriter` — same contract, verified by the same round-trip test suite run against both.
- **I**: small ports — `IProjectFileReader`, `IProjectFileWriter`, `IBoqImporter`, `IPdfRenderer`, `IFileStorage` (Supabase Storage adapter), `IHolidayProvider`, `IClock`, `IPlanRepository`; frontend API client generated from OpenAPI.
- **D**: Domain depends on nothing; Application depends on Domain + ports; Infrastructure implements ports (EF Core/Npgsql→Supabase PG, MPXJ.Net, Aspose, QuestPDF, ClosedXML, Supabase Storage REST); Api wires it up. No EF entities leaking into Domain — map explicitly.

**Auth wiring (Api layer):** `AddAuthentication().AddJwtBearer()` with `Authority`/`MetadataAddress` from `Supabase__Issuer`, `ValidIssuer` pinned, `ValidAudience = "authenticated"`; a claims transformer maps `app_metadata.user_role` → ASP.NET role claims; a `profiles` table (keyed by the JWT `sub` UUID) carries app-level user data, auto-provisioned on first authenticated request.

**Background jobs:** in-process `IHostedService` + `jobs` table (queued/running/done/failed, progress %) — sufficient on an always-on Render instance; the port `IJobQueue` allows moving to a separate Render worker later without touching Application code.

**API sketch (REST, versioned `/api/v1`):** `tenders`, `tenders/{id}/plan` (current revision graph), `plan/{id}/tasks|links|chapters/windows|distribute|schedule` (recalc→dates+slack), `plan/{id}/validate`, `plan/{id}/resources|assignments|histograms`, `plan/{id}/financial-schedule`, `plan/{id}/revisions` (+ `approve`), `plan/{id}/export?format=mspdi|mpp|pdf|xlsx&profile=house|tipo` (→ job id), `jobs/{id}` (+ SSE `jobs/{id}/events`), `imports/boq|mpp` (→ job id), `templates`, `timers`. All endpoints require auth; role policies per route group.

**Data model core:** `Tender 1—n PlanRevision 1—n PlanTask (self-ref tree, ChapterWindow on chapter rows) 1—n TaskLink (type, lag, lagUnit)`, `PlanTask n—m BoqItem (allocation %)`, `Resource 1—n Assignment n—1 PlanTask`, `Calendar (+exceptions) n—1 PlanRevision`, `RevisionFormula 1—n Chapter tag`, `EoClaim`, `ChangeOrder(TM)`, `StatutoryTimer`, `Job`, `AuditEntry`, `Profile`. Store computed dates/slack per revision (denormalized snapshot) so historic revisions render without re-computation. Keep a `TenantId` column discipline from day one (single-tenant today, SaaS-ready).

## 10. Algorithm specifications (port these exactly; they are field-validated)

### 10.1 Chapter-window duration distribution (the auto-planner)
Given a parent with window `[S, S+D)` (integer days) and ordered children `c1..cn` with weights `w_i` (default: leaf count; alternatives: BOQ value, qty×rendimento):
1. `raw_i = w_i / Σw × D` (float sequential share).
2. `d_i = clamp(round(raw_i × stretch), 1, D)`; `stretch = 1.6` when any child is a summary, `1.3` for leaf lists (both configurable). Stretching > 1 creates realistic trade overlap.
3. Offsets: `cum_i = Σ_{j<i} raw_j`; `o_i = round((cum_i / D) × (D − d_i))`; enforce monotonic `o_i ≥ o_{i−1}`.
4. Force the last child to end the window: `o_n = max(o_{n−1}, D − d_n)`, `d_n = D − o_n`; clamp every `d_i ≤ D − o_i`.
5. Links between consecutive siblings: `FS` if `o_i == o_{i−1} + d_{i−1}`, else `SS + (o_i − o_{i−1})d`. **First child gets no predecessor** — it is anchored by its parent (see 10.2 summary-push).
6. Recurse into summary children with their `[S+o_i, d_i)` window.
7. Special profile "TRABALHOS PREPARATÓRIOS / estaleiro": montagem (≈7d at start) → manutenção (full middle, FS) → desmontagem (≈7d at end, FS); "aplicação de planos" tasks span the full window; telas finais/compilação técnica occupy the last ~10d anchored `SS+lag` from the chapter's first task. Make such profiles data-driven (pattern-matching on chapter/task names, editable).
8. User pins/locks (task dates, durations, links) are inviolable; distribution flows around them.
9. Chapter-level links come from the DurationTemplate (e.g. `EST ← DEM SS+7d`, `ARQ ← DEM SS+15d`, specialties `← ARQ SS`, finishing chapters `← TP SS+60d`) applied on chapter rows (tipo profile) or on chapter first-tasks (house profile).

### 10.2 CPM engine — MS Project parity rules (validated against MS Project recalculation)
- Time model: working-minute axis per calendar; **17:00 of day N ≡ 08:00 of day N+1** (boundary equivalence — compare dates normalized to working minutes, never raw timestamps).
- Forward pass: `start(t) = max(project start, constraint SNET, link floors, parent floor)`; FS: `succ.start ≥ pred.finish + lag`; SS: `succ.start ≥ pred.start + lag`; FF: `succ.finish ≥ pred.finish + lag`; SF supported for completeness. Lags in working time of the successor's calendar (support elapsed lags as an option).
- **Summary-link push:** links on summary tasks impose their computed start as a floor on ALL descendants, transitively. Summary dates otherwise roll up (min start / max finish of children). (This is how MS Project behaves; it was verified by simulation on a 1,499-task file with 250 summary links — a fixed-point/topological iteration converges.)
- Milestones: 0d, start-type at 08:00, end-type at 17:00 of the previous day boundary; end milestone pinned `SS + prazo` from the start milestone.
- Backward pass from project finish (or pinned end milestone): late dates → `TotalSlack`; `Critical = TotalSlack ≤ 0` (threshold configurable). Free slack too.
- Determinism: same inputs → identical dates; engine is pure (no clock/timezone dependence; `IClock` injected where "today" matters).

### 10.3 Verification harness (this is a REQUIREMENT, not a nice-to-have)
1. **Round-trip test:** export MSPDI → re-read with MPXJ.Net → compare task-by-task (name, start/finish day, duration, milestone flag, links incl. type+lag, calendar) → **zero divergences allowed**. Run against both writers (free & Aspose) in CI.
2. **Independent forward-pass simulator:** a second, simpler implementation (pure functions over the exported XML) recomputes all dates from links/calendars and compares against the engine — catches parity bugs the engine's own tests can't see. (A Python reference implementation exists from the prior engagement: fixed-point iteration, 17 passes to converge on the 1,499-task file; port the approach.)
3. **Golden fixtures:** the real 058/25 pair (base budget + PT tipo + validated 90-day output) and the 021-24 client reference file become anonymized test fixtures; the generated plan for 058/25 must reproduce the validated chapter windows exactly (e.g. DEMOLIÇÕES day 0+30d, ESTRUTURAS day 7+30d… TOTAL milestone at day 90, 1,092 links).
4. Manual acceptance per release: open an exported file in real MS Project → F9 recalculate → no date shifts, critical path renders red.

## 11. Value-add features already researched (ranked, for the roadmap)
1. BOQ→WBS→cost-loaded pipeline (the product itself — M2/M3/M6). 2. CCP compliance validator (M7 — cheap, protects bids from exclusion; case law: TCA Norte 00796/20.3BEPNF). 3. Cronograma financeiro split by revision formulas (M6 — PT-specific moat, no generic tool does it). 4. Curva S (M6). 5. Labour/equipment histograms from crew templates (M5). 6. Rendimento duration engine with inverse solve (M5). 7. Baselines + progress lines (M9/M10). 8. RevConsig one-click workflow (M9). 9. Autos de medição monthly updates + light EVM (M10). 10. PT holiday calendars (M3). 11. Tender PDF pack (M8). 12. MSPDI/MPX/XER interoperability (M8; XER later for P6 shops). 13. DCMA-14 health check (M7). 14. Template clone-rescale (M2 — biggest throughput multiplier). 15. Share links/comments/audit (M11). 16. What-if scenarios & cross-obra resource view (later). 17. Skip: 4D BIM, site photo capture, EVM bureaucracy.

## 12. Phased delivery & acceptance

**Phase 0 — Walking skeleton (1 sprint):** monorepo scaffolded per §6.1 at `estaleiro/`; `supabase init` + local stack running; empty Clean Architecture solution with `/health`; JwtBearer wired against LOCAL Supabase (login from React shell works end-to-end); EF Core baseline migration applied locally; CI green; **deployed to production**: Render Blueprint (`infra/render.yaml`) live against cloud Supabase, Cloudflare Workers serving the SPA shell, all via §6.1 env vars only; Gantt component spike (render 2,000 rows from fixture); MPXJ.Net read spike as a background job. *Accept: a user can sign up/sign in locally AND in prod; fixture MPP renders in the web Gantt locally; prod `/health` green.*

**Phase 1 — MVP (tender core):** M1, M2.1/2.2/2.4, M3, M4, M7 (FR-7.1/7.2/7.4 subset), M8.1/8.3/8.6 (XML + PDF pack Gantt only, via jobs + Storage). *Accept: J1 journey end-to-end on the 058/25 fixture reproducing the validated 90-day plan; §10.3 harness green; exported XML opens in MS Project with zero date shifts and correct critical path; artifacts downloadable via signed URLs in prod.*

**Phase 2 — Full proposal pack:** M5, M6, M8 complete (incl. Aspose adapter if licensed, Excel, export profiles), M2.3/2.5, M7 complete. *Accept: complete art. 57.º/2 pack (LPU + plano + cronograma financeiro + histograms) generated for a real tender in < 30 min of user time.*

**Phase 3 — Execution phase:** M9 (revisions/baselines/approvals + statutory timers), M10, M11. *Accept: RevConsig flow with invariant validation and 5-day timer; monthly update from an auto de medição produces progress Gantt + EVM report.*

**Working agreements:** `nullable enable` + `TreatWarningsAsErrors` everywhere; .editorconfig + analyzers enforced in CI; conventional commits; ADRs in `docs/adr` for every `⚠ DECIDE`; OpenAPI as the FE/BE contract with generated TS client; every FR lands with tests; no PR without green §10.3 harness; secrets never in the repo (env matrix §6.1 is the single source of configuration truth).

## 13. Open decisions to confirm with the product owner (`⚠ DECIDE` summary)
1. Aspose.Tasks license ($799/$2,397) vs free MSPDI-only export path at launch.
2. Gantt component: Syncfusion Community eligibility (< $1M revenue, ≤ 5 devs, ≤ 10 employees) → else Bryntum ($2,820) vs SVAR PRO ($749+).
3. Supabase plan: Free (no PITR, pauses when inactive) vs Pro $25/mo for production. Render plan: Standard $25/mo (2 GB) confirmed as minimum for MPXJ.Net.
4. Custom domains (`app.<domain>` on Cloudflare, `api.<domain>` on Render) and whether to add the Cloudflare Worker `/api/*` proxy (kills CORS, hides Render URL) once domains exist.
5. Branding for the PDF pack (logo, colors).
6. Anonymization sign-off for using the two real client files as test fixtures.
