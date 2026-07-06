-- ============================================================================
-- 0002_storage_buckets.sql — Supabase-owned objects ONLY.
--
-- SCHEMA OWNERSHIP RULE (docs/APP_PROMPT.md §6.1): EF Core migrations own the
-- application tables in `public`; supabase/migrations own only Supabase-side
-- objects (auth hook, user_roles, these buckets). Never touch EF-owned tables
-- here.
--
-- Private Storage buckets for ALL file artifacts — Render's filesystem is
-- ephemeral, so nothing is ever persisted on the API host:
--   exports — generated deliverables (MSPDI XML, MPP, PDF packs, Excel);
--             downloaded via short-lived signed URLs created by the API.
--   imports — user uploads awaiting background parsing (BOQ Excel, MPP, LPU).
--
-- Both buckets are PRIVATE (public = false): only the API, using the
-- service_role key (server-side env var only), reads/writes them. The browser
-- never talks to Storage directly, and no storage.objects policies are
-- created (deny-all for anon/authenticated; service_role bypasses RLS).
--
-- Idempotent (`on conflict do nothing`) so `db reset` / `db push` re-runs and
-- pre-created dashboard buckets are safe.
-- ============================================================================

insert into storage.buckets (id, name, public)
values
  ('exports', 'exports', false),
  ('imports', 'imports', false)
on conflict (id) do nothing;
