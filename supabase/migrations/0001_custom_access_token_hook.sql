-- ============================================================================
-- 0001_custom_access_token_hook.sql — Supabase-owned objects ONLY.
--
-- SCHEMA OWNERSHIP RULE (docs/APP_PROMPT.md §6.1): EF Core migrations own the
-- application tables in `public`. supabase/migrations own ONLY Supabase-side
-- objects: this auth hook function, its user_roles lookup table, and the
-- storage buckets (0002). NEVER create or alter EF-owned tables here, and EF
-- never touches these objects.
--
-- This migration creates:
--   1. public.user_roles — maps auth.users -> app role (admin|planner|viewer).
--      RLS is enabled with ZERO policies for anon/authenticated (deny-all):
--      the Data API is disabled in production anyway, so this is defense in
--      depth. The API writes/reads it with the service_role key, whose role
--      has the BYPASSRLS attribute. supabase_auth_admin (the auth server's
--      role) does NOT bypass RLS, so it gets an explicit SELECT policy.
--   2. public.custom_access_token_hook(event jsonb) — the Custom Access Token
--      Auth Hook. Registered locally in supabase/config.toml
--      ([auth.hook.custom_access_token]) and in production under
--      Dashboard -> Authentication -> Hooks. It injects
--      claims.app_metadata.user_role into every issued access token,
--      defaulting to 'planner' when the user has no user_roles row. The API
--      maps this claim to ASP.NET roles; authorization data is NEVER read
--      from user_metadata (user-editable).
-- ============================================================================

-- 1. Role lookup table --------------------------------------------------------

create table public.user_roles (
  user_id uuid not null primary key references auth.users (id) on delete cascade,
  role    text not null check (role in ('admin', 'planner', 'viewer'))
);

comment on table public.user_roles is
  'App role per auth user (admin|planner|viewer); absent row = planner. Read by custom_access_token_hook. Supabase-owned — not an EF Core table.';

-- Deny-all RLS: no policies for anon/authenticated; service_role bypasses RLS.
alter table public.user_roles enable row level security;

revoke all on table public.user_roles from anon, authenticated;

-- The auth server executes the hook as supabase_auth_admin, which does not
-- bypass RLS — grant it read access plus an explicit permissive policy.
grant usage on schema public to supabase_auth_admin;
grant select on table public.user_roles to supabase_auth_admin;

create policy "auth admin can read user roles"
  on public.user_roles
  as permissive
  for select
  to supabase_auth_admin
  using (true);

-- 2. Custom access token hook -------------------------------------------------

create or replace function public.custom_access_token_hook(event jsonb)
returns jsonb
language plpgsql
stable
set search_path = ''
as $$
declare
  claims    jsonb;
  user_role text;
begin
  select ur.role
    into user_role
    from public.user_roles ur
   where ur.user_id = (event ->> 'user_id')::uuid;

  claims := coalesce(event -> 'claims', '{}'::jsonb);

  if claims -> 'app_metadata' is null then
    claims := jsonb_set(claims, '{app_metadata}', '{}'::jsonb);
  end if;

  claims := jsonb_set(
    claims,
    '{app_metadata,user_role}',
    to_jsonb(coalesce(user_role, 'planner'))
  );

  return jsonb_set(event, '{claims}', claims);
end;
$$;

comment on function public.custom_access_token_hook(jsonb) is
  'Supabase Custom Access Token Auth Hook: injects app_metadata.user_role (default planner) from public.user_roles into issued JWTs.';

-- Only the auth server may execute the hook.
grant execute on function public.custom_access_token_hook(jsonb) to supabase_auth_admin;
revoke execute on function public.custom_access_token_hook(jsonb) from authenticated, anon, public;
