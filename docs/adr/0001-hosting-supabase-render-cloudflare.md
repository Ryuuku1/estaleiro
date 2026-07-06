# ADR 0001 — Hosting: Supabase + Render + Cloudflare Workers

**Status:** Accepted (fixed by product owner, 2026-07)

## Context

Estaleiro needs managed auth, Postgres, and file storage; an always-on .NET API host (background export/import jobs, MPXJ.Net warm-up); and cheap global static hosting for a React SPA. The team is small — operating Kubernetes or raw VMs is out of scope. EU data residency is required (GDPR, NFR-6). The app must run fully locally and deploy purely by setting environment variables (APP_PROMPT §6.1).

## Decision

- **Supabase** (EU region): Auth (GoTrue, ES256 JWTs), Postgres 17, Storage (private `exports`/`imports` buckets). Local parity via the Supabase CLI Docker stack.
- **Render** (Frankfurt, Docker web service, `standard` plan): the ASP.NET Core API + in-process job worker. Docker is mandatory (.NET has no native Render runtime); `standard` (2 GB) is the minimum for MPXJ.Net (IKVM); paid plan means always-on (free tier spins down and would kill timers/jobs).
- **Cloudflare Workers static assets** (not Pages — maintenance-only per Cloudflare's stated direction): the built SPA, deployed by Workers Builds from `web/`.

Key constraint baked into config: Render has **no outbound IPv6** and Supabase direct DB connections are IPv6-only, so the API always uses the **Supavisor session pooler** (port 5432) — never the transaction pooler (6543) with EF Core.

## Consequences

- Zero code differences between environments; the §6.1 env matrix is the only configuration surface.
- Render's filesystem is ephemeral — every artifact goes to Supabase Storage; downloads are short-lived signed URLs.
- Deploys are platform-native (Render `autoDeployTrigger: checksPass`, Workers Builds on `main`); CI holds no deploy secrets.
- Costs: Render Standard ~$25/mo; Supabase Pro ($25/mo) recommended for PITR (§13.3 open); Cloudflare static assets free.
- Lock-in is modest: Postgres, JWT validation, and S3-style storage are all portable behind ports (`IFileStorage`, standard JwtBearer).
