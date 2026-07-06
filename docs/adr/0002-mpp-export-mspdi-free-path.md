# ADR 0002 — MS Project export: MSPDI XML free path first, Aspose deferred

**Status:** Accepted — **confirmed by PO 2026-07-06: free licenses only; no Aspose purchase.** Export is MSPDI XML; the user converts to `.mpp` externally (MS Project Save As, or an online converter) when a portal demands the binary format. The `IProjectFileWriter` port keeps a licensed writer swappable if this ever changes.

## Context

Exports must open in Microsoft Project with zero date shifts (§10.3 harness). Two writer options:

- **MPXJ.Net 16.1.0** (free, BSD-style): reads all `.mpp` versions, writes **MSPDI XML** — which MS Project opens natively; the user does Save As → `.mpp` if a binary file is required by a jury portal.
- **Aspose.Tasks for .NET 26.5.0** (commercial, $799 Developer Small Business / $2,397 OEM): the only library that writes real binary `.mpp`. Evaluation mode blocks MPP save entirely, so there is no free trial path to production.

The deliverable that matters legally is a schedule the jury can open; MSPDI satisfies that.

## Decision

Ship the **free path** at launch: MSPDI XML export via MPXJ.Net, always available (FR-8.1), plus a one-page "Open in MS Project → Save As .mpp" instruction in the UI (FR-8.2).

Real `.mpp` writing is isolated behind the **`IProjectFileWriter` port** (Application layer). `MspdiWriter` is the default adapter; `AsposeMppWriter` is a drop-in adapter added only if/when the license is bought. Both adapters must pass the identical round-trip test suite (LSP — §9). Purchase decision stays open with the product owner (§13.1).

## Consequences

- No launch blocker and no $799–$2,397 spend before product validation.
- One extra manual step for users who need binary `.mpp`; acceptable per client workflow.
- The round-trip harness (§10.3) runs against the free writer in CI from day one; adding Aspose later only adds a test matrix entry, no engine or use-case changes.
- MPXJ.Net is IKVM-translated: large assemblies, slow cold start — mitigated by warm-up at startup and running exports as background jobs on an always-on instance.
