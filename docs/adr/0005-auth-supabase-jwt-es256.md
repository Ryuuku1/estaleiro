# ADR 0005 — Auth: Supabase JWT (ES256) resource-server pattern with roles via custom access token hook

**Status:** Accepted

## Context

Supabase Auth is fixed as the identity provider (ADR 0001). The API must authenticate every request without handling passwords or identity tables, work identically against the local CLI stack and cloud Supabase, and enforce three roles (Admin / Planner / Viewer). Supabase's legacy HS256 shared-secret signing is deprecated; asymmetric **ES256** signing keys with JWKS discovery are the current default, and the local CLI (≥ 2.71.1) also signs with ES256 — so validation code can be identical everywhere.

## Decision

- The API is a **pure JWT resource server**: `Microsoft.AspNetCore.Authentication.JwtBearer` with `Authority`/`MetadataAddress` derived from `Supabase__Issuer` (OIDC discovery at `/.well-known/openid-configuration`, JWKS at `/auth/v1/.well-known/jwks.json`). The frontend signs in with `supabase-js` and sends `Authorization: Bearer <access_token>`; no password handling or identity tables in the API.
- **Pin `ValidIssuer` explicitly** (known discovery quirk with custom domains) and set **`ValidAudience = "authenticated"`**. Locally the issuer is `http://127.0.0.1:54321/auth/v1`; in prod `https://<ref>.supabase.co/auth/v1` — same env var, no code branch.
- **Roles** live in `claims.app_metadata.user_role`, injected at token issuance by the **Custom Access Token Auth Hook** `public.custom_access_token_hook` reading `public.user_roles` (Supabase-owned migration `supabase/migrations/0001_custom_access_token_hook.sql`); absent row defaults to `planner`. A claims transformer in the API maps the claim to ASP.NET role claims. **Never** read authorization data from `user_metadata` (user-editable).
- Defense in depth: the Supabase **Data API is disabled** in production, and RLS stays enabled with zero policies (deny-all) on every table; only `supabase_auth_admin` gets an explicit SELECT policy on `user_roles`. The `service_role` key exists only on the API host (Render env var).

## Consequences

- Zero code differences between local and prod token validation (NFR-9); JWKS rotation is handled automatically by the bearer middleware.
- Role changes take effect on the next token refresh (≤ `jwt_expiry`, 1 h) — acceptable; force sign-out for immediate revocation.
- The hook function and `user_roles` table are Supabase-CLI-owned schema — EF Core migrations must never touch them (ownership split documented in README).
- Admin tooling for assigning roles (writing `user_roles`) goes through the API with the service-role connection; until it exists, rows are set via SQL/Studio.
