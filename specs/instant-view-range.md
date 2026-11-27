# Instant view range

## Why this document exists

This spec settles how GGNet handles an `Instant` x view that extends beyond the range NodaTime can
represent. It reconciles deferred-register row D-07 (lifted from the touch-interaction-refactor
Task, audit-02 FINDING-06, 2026-11-15; activation ratified at the deferred review of 2026-11-27)
with the code at `63942ee` and with the engineer's ruling of 2026-11-27 recorded under
[Rulings at binding](#rulings-at-binding).

It is bound by `plan/instant-view-range/task-plan.md` and immutable from then on. Changed intent or
a falsified premise supersedes it.

## Outcome

A `Plot` on an `Instant` x axis renders for every finite view window, however far the user zooms
or pans. Zooming out past the representable range no longer leaves the plot blank until the host
resets the view, and no longer drives touch to `unavailable`. Views inside the range behave
exactly as before.

## Scope

### 1. The scale renders any finite view

- `InstantPosition.Commit` keeps `Range` equal to the committed view, whatever its size, so a
  frame's stamped bounds still match the window the browser sent.
- Only the instants used for breaks, labels and date titles are bounded to what NodaTime can
  represent and format in the scale's zone. A break outside that bound is not drawn.
- `InstantPosition.Unmap` returns null for a coordinate that is not a representable `Instant`,
  instead of throwing.

### 2. Reading the view back

- `PlotContext.XView` and `ViewChange.X` report an out-of-range window with each out-of-range
  bound replaced by `Instant.MinValue` or `Instant.MaxValue`. A window inside the range is
  reported exactly, as today.
- The `///` text of `XView` and `ViewChange.X`, and the README line on `XView`, say so.

### 3. Inspection at an unrepresentable position

- Hover, touch inspection, the keyboard step and the readings conversion (`InspectAxis.Value`) do
  not throw when the position under the pointer, or the edge of the view, is not a representable
  `Instant`. No inspection is set from such a position.
- A representable position inside a view that is wider than the range is inspected as usual.

### 4. Tests

- Component cases in both `RenderMode.Interactive` and `RenderMode.InteractiveAuto`, a wheel case,
  scale-level cases, and one browser case, as the acceptance criteria name them.

## Out of scope

- Bounding the zoom or pan itself (a maximum window). Ruled out at binding (R-1).
- The quality of breaks and labels at spans of many centuries. They must exist without an
  exception; their choice of unit and text is not specified here.
- Y axes and the other position scales. `DateTimePosition` already bounds a view to its index
  range; `Extended`, `Log10` and `DiscretePosition` convert nothing to an `Instant`.
- Reporting render failures to the host under `RenderMode.Interactive`, where they are only
  logged.
- Register rows D-01, D-06, D-08 and D-09.

## Constraints

- `Range` equals the committed view on every `Instant` commit that has a view. A guard that
  rejects or alters the window is not a repair: the browser would never see matching bounds.
- No public signature changes. The public API snapshot is unchanged; only `///` text changes.
- For a view inside NodaTime's range, breaks, labels and titles are unchanged. No gallery golden
  changes, and the existing `InstantAxisTests` pass unmodified.
- Repository rules apply: invariant culture, the four comment tags under `src/`, exhaustive union
  switches, and the scoped guides for each edited surface.
- No commits, staging or other index changes by the agent (`AGENTS.md`, Scope and Authority).

## Verified premises

Checked against `63942ee` on 2026-11-27.

- `InstantPosition.Commit` (`src/GGNet/Scales/InstantPosition.cs:51-55`) converts `Range.min` and
  `Range.max` with `Instant.FromUnixTimeMilliseconds((long)…)` after `CommitViewRange`, and
  converts every break the same way (line 82). `Unmap` (line 134) does the same.
- `Position.CommitViewRange` (`src/GGNet/Scales/Position.cs:39-52`) accepts any finite window;
  `Data.Position.SetView` validates finiteness only.
- Three routes hand the scale an arbitrary finite window: `Panel.OnWheelAsync`
  (`Panel.razor.cs:318`), `Panel.OnTouchNavigateAsync` (`:634`), and pan commits. `SetXView` takes
  `Instant` bounds and cannot itself leave the range.
- `PlotContext.ReadView` (`src/GGNet/PlotContext.State.cs:110-134`) calls `scale.Unmap` on both
  bounds, and `Plot.ReportViewAsync` reads `Context.XView` when `ViewChanged` has a delegate.
- `Unmap` is also called from `Plot.StepAsync` (`Plot.razor.cs:334`), the hover path
  (`Panel.razor.cs:398`) and `OnTouchInspectAsync` (`:682`); `InspectAxis.Value`
  (`src/GGNet/Readings/InspectAxis.cs:34`) converts with `Instant.FromUnixTimeTicks`.
- `InteractiveRenderModeHandler` (`src/GGNet/Rendering/InteractiveRenderModeHandler.cs:107-115`)
  catches a render exception and logs it, emitting no frame.
- `GGNet.Headless.Tests` sees GGNet's internals (`src/GGNet/GGNet.csproj:15`), and
  `TwoFingerNavigationTests` already drives `OnTouchNavigateAsync` in both render modes.

Not re-run for this spec, taken from the earlier challenge's probe (touch-interaction-refactor
audit-02-challenge, FINDING-06): `Instant.FromUnixTimeMilliseconds` throws
`ArgumentOutOfRangeException` outside about −3.78e14 to 2.53e14 ms, and the eighth tenfold
widening from a 4.5 hour window fails to render. STEP-01's fail-first run settles it on this tree.

## Rulings at binding

- R-1 (engineer, 2026-11-27): `XView` and `ViewChange.X` report an out-of-range window clamped to
  `Instant.MinValue` / `Instant.MaxValue`. Not null, and the zoom is not bounded.

## Acceptance criteria

| Criterion | Falsifiable condition |
|---|---|
| ACCEPTANCE-01 | Touch widening renders: from a 4.5 hour `Instant` window, twelve successive tenfold widenings through `OnTouchNavigateAsync`, in `RenderMode.Interactive` and in `RenderMode.InteractiveAuto`, each produce a frame carrying its revision and exactly the bounds sent, and a later data-only refresh renders. |
| ACCEPTANCE-02 | Scale: for views beyond the range on the low side, the high side and both, `InstantPosition.Commit` does not throw, `Range` equals the view, every break lies inside the view and is a representable `Instant`, each break has a label, and `Unmap` returns null outside the range and the exact `Instant` inside it. |
| ACCEPTANCE-03 | Wheel: 120 zoom-out notches at the default `ZoomStep` on an `Instant` axis each render at component level; in a browser, wheeling an `Instant` demo plot out past the range leaves the plot rendered with no circuit or page error, and resetting the view restores the original axis labels. |
| ACCEPTANCE-04 | Read-back: for an out-of-range window `XView` and `ViewChange.X` hold `Instant.MinValue` and/or `Instant.MaxValue` in place of each out-of-range bound and raise no exception; for an in-range window they are exact to the millisecond as before; the `///` text and README say so. |
| ACCEPTANCE-05 | Inspection: with a view wider than the range, hover, touch inspection and the keyboard step at an unrepresentable position do not throw and set no inspection, and a representable position in the same view is inspected. |
| ACCEPTANCE-06 | Unchanged inside the range: every gallery golden and the public API snapshot are unchanged, and `InstantAxisTests` pass unmodified. |
| ACCEPTANCE-07 | Gates on the final tree: `dotnet build GGNet.slnx -warnaserror`, `dotnet test GGNet.slnx`, both `dotnet format` checks, and `GGNET_E2E=1 dotnet test --project tests/GGNet.E2ETests` with every browser case executed. |
