# ADR 0004 — Solution format: `.slnx` (XML) instead of legacy `.sln`

**Status:** Accepted

## Context

The .NET solution needs a solution file for `dotnet build`/`dotnet test`/IDE loading. The legacy `.sln` format is a brittle, GUID-heavy text format that produces noisy diffs and frequent merge conflicts. .NET SDK 9 introduced `.slnx` (a minimal XML format) as opt-in; with **.NET SDK 10** it is the default, fully supported by `dotnet` CLI, MSBuild, Visual Studio, and Rider. APP_PROMPT §6.1 shows `Estaleiro.sln` in the tree sketch, but the project targets SDK 10 from day one.

## Decision

Use **`api/Estaleiro.slnx`** as the single solution file. All tooling references it explicitly:

- CI: `dotnet restore|build api/Estaleiro.slnx` (`.github/workflows/ci.yml`)
- Local: `dotnet build api/Estaleiro.slnx`
- No parallel `.sln` is kept — one source of truth.

## Consequences

- Clean, human-readable diffs; project add/remove is a one-line change; near-zero merge conflicts.
- Requires .NET SDK 10+ and current IDEs — already a hard prerequisite (`net10.0` everywhere).
- Any tooling that only understands legacy `.sln` (some older analyzers/scripts) must be pointed at project files instead; none is in use today.
- The APP_PROMPT tree's `Estaleiro.sln` name is superseded by this ADR.
