# Estaleiro

**Import a bill of quantities, apply chapter-level target durations, and generate a fully linked, critical-path-computed, resource-loaded, cost-loaded work schedule — exportable as MS Project files and tender-ready PDF packs — then manage every legally mandated revision of that plan through the life of the contract.**

Estaleiro automates the *plano de trabalhos* and companion deliverables (LPU, cronograma financeiro) required by Portuguese public-procurement law (CCP) for construction tenders, replacing a manual Microsoft Project workflow.

The full specification is [`docs/APP_PROMPT.md`](docs/APP_PROMPT.md) — it is the single source of truth for domain conventions (§5), stack (§6), environments (§6.1) and algorithms (§10). Architecture decisions live in [`docs/adr/`](docs/adr/).

## Repository map

```
estaleiro/
  api/                      # .NET 10 solution (Estaleiro.slnx, C# 14, Clean Architecture)
    src/Estaleiro.Domain/           # pure C# — scheduling engine, model, CCP validation
    src/Estaleiro.Application/      # use cases + ports
    src/Estaleiro.Infrastructure/   # EF Core (Supabase PG), MPXJ.Net, QuestPDF, ClosedXML, Storage
    src/Estaleiro.Api/              # minimal APIs, Supabase JWT bearer, /health
    tests/                          # xunit.v3 test projects + Playwright E2E
    Dockerfile                      # multi-stage build for Render
  web/                      # React 19 + TypeScript + Vite SPA (Cloudflare Workers static assets)
  supabase/                 # Supabase CLI project: config.toml, migrations/, seed.sql
  infra/render.yaml         # Render Blueprint for the API
  scripts/dev.ps1           # one-shot local dev orchestrator
  docs/APP_PROMPT.md        # the spec
  docs/adr/                 # architecture decision records
  fixtures/                 # real client files — GITIGNORED, not in the repo (see below)
  .github/workflows/ci.yml  # build + test + lint gate
  .env.example              # documented env matrix (local values)
```

## Run local

### Prerequisites

- **.NET 10 SDK**
- **Node 24** (with npm)
- **Docker Desktop** (for the local Supabase stack and Testcontainers-based tests)
- **dotnet-ef** CLI tool: `dotnet tool install --global dotnet-ef`

### First-time setup

```powershell
# 1. Install dev tooling (Supabase CLI) at the repo root, and web deps
npm install
npm --prefix web install

# 2. Start the local Supabase stack (Auth/Postgres/Storage on Docker)
npx supabase start

# 3. Print local URLs and keys
npx supabase status

# 4. Create env files from the committed examples and paste the keys in:
#    - copy .env.example            -> .env            (API: paste service_role key)
#    - copy web/.dev.vars.example   -> web/.env.local  (Web: paste anon key)

# 5. One-shot: applies EF Core migrations, starts API (5000) and Web (5173)
./scripts/dev.ps1
```

Local endpoints once running: Supabase API gateway `http://127.0.0.1:54321`, Postgres `127.0.0.1:54322`, Studio `http://127.0.0.1:54323`, captured auth emails `http://127.0.0.1:54324`, API `http://localhost:5000`, Web `http://localhost:5173`.

### Day-to-day commands

```powershell
./scripts/dev.ps1                 # start everything (add -SkipSupabase if the stack is already up)
npm run dev:db                    # supabase start (root package.json script)
npm run dev:api                   # dotnet run --project api/src/Estaleiro.Api
npm run dev:web                   # vite dev server
npx supabase db reset             # re-apply supabase/migrations + seed.sql (Supabase-side objects)
dotnet ef database update --project api/src/Estaleiro.Infrastructure --startup-project api/src/Estaleiro.Api
dotnet build api/Estaleiro.slnx   # must be 0 warnings (TreatWarningsAsErrors)
dotnet test api/tests/Estaleiro.Domain.Tests
npx supabase stop                 # stop the Docker stack
```

Auth works fully offline: the local Supabase CLI signs JWTs with **ES256** (same as production), so the API's token-validation code is identical in both environments — only env vars differ (see the matrix in `.env.example` and APP_PROMPT §6.1).

## Deploy

Deploys are platform-triggered — CI (`.github/workflows/ci.yml`) only builds/tests/lints; no deploy secrets live in GitHub.

### 1. Supabase project (once per environment)

1. Create the project in an **EU region** (GDPR; must match Render's Frankfurt region). Pro plan ($25/mo) recommended for production backups/PITR (open decision, APP_PROMPT §13.3).
2. **JWT signing keys:** if the project is on the legacy HS256 shared secret, migrate — Dashboard → Settings → JWT Signing Keys → Migrate → Rotate — so tokens are asymmetric **ES256** validated via JWKS.
3. **Disable the Data API** (Settings → Data API → off). The frontend never queries the database directly; RLS stays enabled deny-all on every table as defense in depth.
4. Apply Supabase-side migrations: `npx supabase link --project-ref <ref>` then `npx supabase db push` (creates `public.user_roles`, the auth hook function, and the private `exports`/`imports` buckets; the bucket insert is idempotent).
5. **Register the auth hook:** Dashboard → Authentication → Hooks → Custom Access Token → Postgres function `public.custom_access_token_hook`. (Locally this is wired in `supabase/config.toml`.)
6. **Auth providers:** email/password at minimum (magic link optional). Set Site URL to the production web origin (`https://app.<domain>`) and add redirect URLs for local dev (`http://localhost:5173`).
7. Note the **session pooler** connection string (Connect → Session pooler) and the `service_role` key for Render.

### 2. Render (API) — `infra/render.yaml` Blueprint

Create a Blueprint from the repo; Render reads `infra/render.yaml` (Docker web service, Frankfurt, `standard` plan — minimum 2 GB for MPXJ.Net, always-on). Fill the `sync: false` env vars in the dashboard:

- `ConnectionStrings__Default` — the **Supavisor SESSION pooler** string:
  `Host=aws-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=…;SSL Mode=Require;Maximum Pool Size=10`
  **Warning:** Render has no outbound IPv6 and Supabase direct connections (`db.<ref>.supabase.co:5432`) are IPv6-only — the direct string will not work from Render. Never use the transaction pooler (port 6543) with EF Core.
- `Supabase__Url` = `https://<ref>.supabase.co`, `Supabase__Issuer` = `https://<ref>.supabase.co/auth/v1`
- `Supabase__ServiceRoleKey` — server-side only, never shipped to the browser
- `Cors__AllowedOrigins__0` = the web origin

Deploys trigger on push to `main` after CI is green (`autoDeployTrigger: checksPass`). Health checks hit `/health`. EF Core migrations against production also run over the session pooler string.

### 3. Cloudflare (Web) — Workers Builds

Workers **static assets** (not Pages). In the Cloudflare dashboard create a Workers Builds Git integration: root directory `web/`, build command `npm run build`, deploy command `npx wrangler deploy` (config in `web/wrangler.jsonc`, SPA fallback enabled). Set the build variables — they are build-time inlined by Vite:

- `VITE_SUPABASE_URL` = `https://<ref>.supabase.co`
- `VITE_SUPABASE_ANON_KEY` = production anon key
- `VITE_API_URL` = the Render URL (or `https://api.<domain>`)

Push to `main` = production deploy; other branches get preview URLs on the PR.

## Schema ownership — who migrates what

Two migration systems touch the same Postgres database; they own **disjoint** sets of objects and must never touch each other's:

| Owner | Tool | Objects |
|---|---|---|
| **EF Core** (`api/src/Estaleiro.Infrastructure`) | `dotnet ef migrations` / `database update` | All application tables in `public` (tenders, plans, tasks, links, resources, jobs, profiles, …) |
| **Supabase CLI** (`supabase/migrations/`) | `npx supabase db reset` (local) / `db push` (prod) | Supabase-side objects only: `public.user_roles`, `public.custom_access_token_hook`, `storage.buckets` rows, RLS deny-all statements |

Rules: EF never references `user_roles` or storage objects in a migration; Supabase migrations never create/alter EF-owned tables. RLS is enabled deny-all everywhere (the API connects as `postgres`/service-role and bypasses it; the Data API is disabled in production).

## Fixtures (gitignored)

`fixtures/` contains **real client files** (reference MPP plans, PT tipo, LPU, validated 90-day schedule and `schedule.json` golden output) used by the round-trip and golden tests. They are **not committed** — anonymization sign-off is pending (APP_PROMPT §13.6). Tests that need them self-skip (`Assert.Skip`) when the files are absent, so CI stays green without them. Ask the product owner for the fixture pack to run the full harness locally.

## CI

`.github/workflows/ci.yml`: API restore/build (warnings are errors)/test (Domain, Application, Infrastructure incl. Testcontainers) + Web lint/typecheck/build, on every PR and push to `main`. Render and Cloudflare deploy on green `main` builds.
