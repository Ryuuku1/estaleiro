# Estaleiro.Domain.Scheduling

Pure C# (zero dependencies) port of the field-validated scheduling algorithms
(APP_PROMPT §10.1 duration distribution, §10.2 CPM engine, §5 house conventions).
Reference implementations: `build_plan.py` (distribution + 058/25 golden plan) and
`simulate_engine.py` (fixed-point MS Project parity simulator). Parity is enforced by the
golden tests in `Estaleiro.Domain.Tests` against `fixtures/schedule.json`
(1,498 tasks, 1,092 links, zero divergences allowed).

## Time model — working minutes (wm)

Everything schedules on an integer **working-minute axis**: wm 0 = 08:00 of day 0, one working
day = `WorkCalendar.MinutesPerDay` wm (480 on the house calendar).

- **Key invariant:** `17:00 of day N ≡ 08:00 of day N+1 ≡ (N+1)·480 wm`. Comparisons always
  happen in wm, never on raw timestamps.
- `WorkCalendar.SevenDayHouse()` — the client house calendar (§5): 7-day week,
  08:00–12:00 + 13:00–17:00, zero exceptions. The only calendar implemented today;
  `IsWorkingDay` is the seam for 5-day + PT-holiday calendars (FR-3.5).
- Conversions: `StartOfDay`/`EndOfDay` (day index + `day0` → 08:00/17:00 `DateTime`),
  `WmToDateTime`, `DateTimeToWm` (port of `dt_to_wm`, clamps pre-08:00, the 12:00–13:00 lunch
  hour and post-17:00), `MilestoneToDateTime` (end-kind milestones on a day boundary render at
  17:00 of the previous day), `DaysToWm`.

## Model

- `LinkType` — `FinishToStart | StartToStart | FinishToFinish | StartToFinish`;
  `ToPtNotation()` gives the PT MS Project notation (FS → "", SS → "II", FF → "CC", SF → "IC"),
  plus `ToAbbreviation`/`ParseAbbreviation` ("FS"…).
- `TaskLink(PredecessorId, Type, LagWm)` — lag in wm (1 day = 480), negative = lead.
- `DayLink(PredecessorId, Type, LagDays)` — the distributor's whole-day variant;
  `ToTaskLink(calendar)` converts.
- `PlanTask` — immutable node: `Id`, `Name`, `DurationWm`, `IsMilestone` + `MilestoneKind`
  (`Start` at 08:00 / `End` at prior-day 17:00 — same wm position, different rendering),
  `Predecessors`, `Constraint` (`TaskConstraint.Asap` or
  `TaskConstraint.StartNoEarlierThan(wm)`), `Children`/`Parent` tree. Trees are built bottom-up;
  a node attaches to at most one parent. Milestones have zero duration and no children.

## CpmScheduler (§10.2)

`new CpmScheduler().Schedule(rootTasks, options)` → `ScheduleResult`.

- **Forward pass** (exact port of the validated simulator): per task,
  `floor = max(project start, SNET, link floors, parent floor)` with link floors
  FS `pred.finish+lag`, SS `pred.start+lag`, FF `pred.finish+lag−dur`, SF `pred.start+lag−dur`.
  A summary's floor (its own link floors ∨ inherited) pushes **transitively onto all
  descendants** — this is how MS Project treats links on summaries. Leaves take
  `start = floor`, `finish = start + dur`; summaries roll up min child start / max child finish;
  iterate to a fixed point (document order down, reverse order up). Cap:
  `ScheduleOptions.MaxIterations` (200) → `ScheduleConvergenceException`. The reference
  1,499-task plan converges in ~17 iterations.
- **Backward pass** (mirror) from `ProjectFinishWm` (default: max computed finish): successor
  links impose finish ceilings (FS/FF) and start ceilings (SS/SF); a summary's finish ceiling
  pushes onto all descendants (mirror of the floor push); a start ceiling on a summary
  constrains the summary row itself (it binds the min-child start, not each child). Yields
  `LateStartWm`/`LateFinishWm`, `TotalSlackWm = min(LS−ES, LF−EF)`,
  `FreeSlackWm = min(TotalSlack, min successor headroom at early dates; project finish headroom
  when the task has no successors)`, `IsCritical = TotalSlackWm ≤
  ScheduleOptions.CriticalSlackThresholdWm` (default 0). With the default finish anchor,
  `TotalSlackWm ≥ 0` everywhere.
- **Cycle detection** (FR-3.4): structural check before scheduling over the constraint-flow
  graph (two nodes per task so hierarchy containment and links compose); throws
  `CircularDependencyException` with the offending `CyclePath` (task ids) in the message.
  Catches cycles through summaries (e.g. a summary linked after its own descendant).
- Validation: duplicate ids and links to unknown ids throw `ArgumentException`.
- Deterministic and pure: same inputs → identical output; no clock/timezone dependence.
- Performance: full schedule (forward + backward + slack) of 2,000 tasks in well under 200 ms
  (NFR-1, FR-4.4); guarded by a perf test.

## DurationDistributor (§10.1)

Exact port of `build_plan.py::distribute()` — whole working days, Python `round()`
semantics (`Math.Round(…, MidpointRounding.ToEven)`), same float evaluation order:

1. `raw_i = w_i / Σw · D` — weights from `IDurationWeightStrategy`
   (`LeafCountWeightStrategy` default; value/rendimento strategies later), clamped ≥ 1.
2. `d_i = clamp(round(raw_i · stretch), MinDurationDays, D)`; stretch =
   `DistributionOptions.SummaryStretch` (1.6) if any child is a summary else `LeafStretch` (1.3).
3. `o_i = round((cum_i/D) · (D − d_i))`, forced monotonic.
4. Last child pinned to the window end; every `d_i` clamped to `D − o_i`.
5. Sibling links: FS+0 when contiguous (`o_i == o_{i−1} + d_{i−1}`), else `SS + (o_i − o_{i−1})`;
   the **first child has no predecessor** (anchored by the parent floor, §10.2).
6. Recurse into summary children with their sub-window. Single child: a summary gets the whole
   window; a leaf gets `max(MinDurationDays, D)`.

Output goes into a `DistributionPlan` (`Assign` / `Assignments` keyed by task id, values in
days via `PlanAssignment`), which also provides:

- **Pins** (FR-3.3 minimal viable): `Pin(taskId)` — a pinned task's assignment is never
  overwritten (`Assign` no-ops, `Rollup` keeps its window); the distributor links neighbouring
  siblings around the pinned task's actual window.
- **`Rollup(node)`** — exact port of `rollup()`: bottom-up span for unassigned summaries
  (min child start / max child end), keeping predecessors of already-assigned summaries;
  id 0 (project summary row) is never assigned.

`WbsNode` is the structural input tree (id/name/children, `LeafCount`).

## Units convention

| Layer | Unit |
| --- | --- |
| Distribution (§10.1), `DistributionPlan`, `DayLink` | whole working days |
| Engine (§10.2), `PlanTask`, `TaskLink`, `TaskSchedule` | working minutes (wm) |

Convert with `WorkCalendar.DaysToWm` / `DayLink.ToTaskLink`.
