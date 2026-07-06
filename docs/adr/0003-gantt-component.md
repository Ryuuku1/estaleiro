# ADR 0003 — Gantt component: reject SVAR wx-react-gantt; custom read-only spike for Phase 0

**Status:** Accepted — **confirmed by PO 2026-07-06: free licenses only; no commercial Gantt purchase.** The custom license-clean Gantt is the product component and will grow editing capabilities incrementally (windows editing, link editing, inline duration edit).

## Context

The Gantt editor is the core UI: virtualized 2,000+ rows, tree grid, dependency editing, critical-path highlighting, baselines (FR-3.1). APP_PROMPT §6 lists three candidates: Syncfusion ej2-react-gantt (free Community License if the client qualifies: < $1M revenue, ≤ 5 devs, ≤ 10 employees), Bryntum Gantt (Small Team $940/dev, min 3 = $2,820), and SVAR React Gantt as the budget fallback under the assumption "core MIT; PRO adds critical path/baselines".

That assumption was checked against the npm registry on **2026-07-06**: package `wx-react-gantt` (latest 1.3.1) declares **`license: "GPLv3"`** — not MIT — and is deprecated. Its successor `@svar-ui/react-gantt` (2.7.1) is MIT, but the free core still lacks critical path and baselines (PRO $749–$1,899 adds them), and critical-path rendering is a hard client requirement — so neither SVAR package is a viable free fallback. GPLv3 in particular is incompatible with this proprietary product.

## Decision

1. **Reject `wx-react-gantt`** (GPLv3, deprecated). Do not adopt `@svar-ui/react-gantt` free core either (missing critical path/baselines).
2. **Phase 0** ships a **custom, license-clean, read-only Gantt spike**: virtualized tree grid + SVG/canvas timeline bars (using already-installed MIT deps: `@tanstack/react-virtual`, React 19), sufficient to render the 2,000-row fixture and critical tasks in red. No editing.
3. The **buy decision** (Syncfusion Community-eligibility verification vs Bryntum) stays open with the product owner (§13.2) and must be resolved before Phase 1's editable Gantt (FR-3.1).

## Consequences

- Phase 0 acceptance ("fixture MPP renders in the web Gantt") is met with zero license risk or spend.
- The spike is throwaway-by-design; budget Phase 1 time to integrate the purchased/eligible component, including its virtualization and dependency-editing model.
- Frappe-gantt / gantt-task-react remain excluded (no critical path, no virtualization).
- License checks of npm metadata are now a required step before adopting any UI component.
