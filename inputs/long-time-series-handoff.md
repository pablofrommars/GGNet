# Why this document exists

This hands GGNet the pre-work that ziggy-brew's runbook unit U29, "Charts over long batches", needs. The ziggy-brew simulation Task session wrote it on 2026-11-26, against GGNet `5dfcab8`. That commit is both the one ziggy-brew pins and this clone's HEAD. This session changed no GGNet file.

Each claim below is labelled **observed** (seen running) or **from the code** (read, not measured). None of the costs has been measured in a browser. The first item of the pre-work is that measurement.

## What happened (observed)

- Opening the ziggy-brew Portal's Fermenter page for a batch pitched 30 days earlier (the simulation's "yellow" fermenter) froze the browser tab. The engineer could not leave the page.
- The Portal server stayed idle (0.3 % CPU) with no error in its log, and returned the history (one point per minute, about 43,200 points) in 0.7 s.
- A batch pitched 5 days earlier (about 7,200 points) renders and stays interactive.
- Until ziggy-brew's own `TimeSerie<T>` was fixed on the same day, its indexer walked the series on every call, so no batch of this age had ever drawn. This load has never been exercised against GGNet before.

## How the Portal uses GGNet (from the code)

The usage is in ziggy-brew's `source/ZiggyBrew.Portal/Components/UI/Graph/FermentationCharts.razor.cs` (`BuildPlots`) and `FermentationCharts.razor`.

- **Data source.** All four Plots share one source: ziggy-brew's `TimeSerie<T>`, an `IReadOnlyList<Point<T>>` over an `ImmutableSortedSet`. Indexing is O(log n), and a reader keeps the snapshot it started on. It holds one point per minute since pitch.
- **The four Plots.** Each is `Width=720` or `700` by the same height.
  - The overview has three panels:
    - gravity, as `Geom_Line` with two `Geom_HLine`;
    - temperature, as `Geom_Line` plus a dotted, `piecewise` setpoint `Geom_Line`;
    - pressure, the same as temperature.
  - There are three detail Plots:
    - gravity;
    - temperature plus setpoint, over a second panel with two `Geom_Bar(position: Dodge)`. One is cooling (`y = cooling ? -1 : 0`) and one is heating (`heating ? 1 : 0`), both with `InspectPolicy.Containing`.
    - pressure plus setpoint.
- **X axis.** Every Plot uses `Scale_X_Instant(formatter: new InstantFormatter("H:mm", "Europe/Stockholm"))`.
- **Interactivity.**
  - Pan and pinch on X, a crosshair, and touch inspection.
  - The overview and detail views are kept in sync through `ViewChanged`, followed by `ZoomToXAsync` or `ResetViewAsync`.
- **Live updates.** Every telemetry snapshot updates the source and calls `RefreshAsync(RenderTarget.Render)` on each Plot. The controllers report every few seconds and the gravity sensor once a minute.

## What the code shows

1. **Every pass visits the whole source.** `Geom.Train()` and `Geom.Shape()` loop over every item (`src/GGNet/Geoms/Geom.cs:70-89`, `146-158`), whatever the view. `Line.Shape` adds every mapped point to its path (`Geoms/Line/Line.cs:154-188`), and the view is applied only by the panel's clip. So zooming to one hour of a 30-day series still shapes and sends all 43,200 points.
2. **One line is one path holding every point.** There is one `Shapes.Path` per (colour, line type). The Portal has five line geoms in the overview and five across the details, so one refresh builds and sends about ten paths of 43,200 vertices each.
3. **Bars are quadratic to shape and send one element per point.**
   - `Bar.Shape` searches the `bars` list linearly for an equal x (`Geoms/Bar/Bar.cs`, around 168-178). That makes shaping O(n²) in the number of distinct x values: about 9×10⁸ comparisons for 43,200 minutes, per bar geom, per render.
   - `Dodge` calls `AddRect` for every bar whether its height is zero or not.
   - The temperature detail Plot therefore emits 86,400 `<rect>` elements, most of them zero-height.
4. **The Instant axis does not follow calendar boundaries or the span.**
   - `InstantPosition.Commit` takes its breaks from `Wilkinson.Extended(Instant, Instant)` (`Scales/InstantPosition.cs:52`, `Scales/Common/Wilkinson.cs:160`). That works on Unix seconds scaled to seconds, minutes, hours, days or weeks, with no time zone.
   - As a result, day breaks fall at UTC midnight rather than local midnight.
   - One formatter labels every span, so a 30-day view in `H:mm` shows times of day and no dates.
   - The discrete `DateTimePosition` already labels two tiers: times as labels plus a day title row (`Scales/DateTimePosition.cs`, around 165-213). That is a precedent for a date tier.
5. **`ViewChanged` is the right hook for resampling.**
   - It is raised once per committed change: the end of a wheel zoom or drag pan, a reset, or a host command. A drag preview raises nothing (`Components/Plot.razor.cs:32-34`, `596-664`).
   - It carries the windows in data units, but not the panel's width in pixels.

## Pre-work U29 needs from GGNet, in priority order

1. **Measure first.**
   - Build a deterministic harness, through `GGNet.Headless` (`AsStringAsync`), that rebuilds the Portal's four Plot specifications above. Run it on 7,200 and 43,200 one-minute points, with a realistic relay duty cycle for the bars.
   - Record for each Plot: the Train and Shape time, the SVG byte size, and the counts of `<path>` vertices and `<rect>` elements.
   - Also run it with the bar panel removed, to separate the bar cost from the path cost.
   - Optionally, time the browser in the Demo under `GGNET_E2E=1`, to tie SVG size to how long the browser stays frozen.
   - Acceptance: the numbers are recorded with the commit. This step decides how much of items 2 to 5 is needed.
2. **Linear bar shaping.**
   - Key the x lookup in `Bar.Shape` (a dictionary, or a merge, since sources are usually sorted).
   - Decide whether a zero-height bar emits a rect. The Portal relies on `InspectPolicy.Containing` readings, not on hovering a rect; check that inspection does not depend on those elements.
   - Acceptance: shaping time grows linearly in the harness, and the gallery goldens are unchanged or deliberately re-pinned.
3. **On/off state drawn as intervals.**
   - Provide a way to draw one rectangle per run of consecutive "on" points, so the element count follows the relay cycles rather than the minutes.
   - It could be a new interval geom (xmin, xmax, ymin, ymax), or a run-length stat in front of `Geom_Bar` or `Geom_Tile`.
   - `InspectPolicy.Containing` must still report On or Off at any x.
   - Acceptance: a 30-day duty-cycle series draws as tens to hundreds of rects, not tens of thousands.
4. **Line thinning that follows the view and the resolution.** Draw at most about one bucket per pixel column of the visible window, keeping each bucket's minimum and maximum (and its first and last point) so that peaks and threshold crossings survive.
   - Rebuild on each committed view.
   - Cover a margin beyond the window, so a drag preview, which transforms the committed frame, does not show blank edges.
   - Cull points outside the window, keeping one neighbour on each side so the line runs to the edge.
   - Keep inspection readings on the full-resolution source.
   - The open choice is where the thinning lives:
     - **In GGNet (recommended).** The panel knows both its width in pixels and the view, and every consumer benefits.
     - **In the host.** GGNet would expose the panel's width in pixels, through `ViewChange` or a query, and the Portal would resample its source on `ViewChanged`.
   - Acceptance: the number of vertices per series is bounded by the panel's width, not by the point count, for any view of the 43,200-point series. Readings are unchanged.
5. **A time axis that follows the calendar and the span.**
   - Breaks at local calendar boundaries in the formatter's time zone, correct across DST: minute, 5 and 15 minutes, hour, 3 and 6 hours, day, week.
   - Labels that follow the span: times within a day, dates across days, and a date tier (as in `DateTimePosition`'s titles) when the view crosses midnight.
   - A way to keep today's fixed formatter.
   - Acceptance: views of 2 hours, 2 days and 30 days in `Europe/Stockholm` label sensibly, and a DST-transition day has correct breaks.

**Awareness only, not pre-work:** each live refresh re-trains and re-shapes all the data. Ziggy-brew's U29 plans to throttle the redraw, at most once a minute since the data is per minute. Incremental shaping in GGNet is worth considering only if item 1 shows that refresh cost still dominates after items 2 to 4.

## Questions for the GGNet author

- Does thinning live in GGNet (item 4, recommended) or in the host?
- Should thinning be opt-in (a parameter on `Geom_Line`, `Geom_Area` and `Geom_Ribbon`) or apply above a point threshold, so that the existing goldens hold?
- Is a zero-height bar meaningful anywhere in GGNet?
- For on/off state, a new interval geom or a stat on an existing geom?

## Boundaries

- This handoff changes nothing in ziggy-brew.
- Ziggy-brew pins GGNet by commit (`source/dependencies/GGNet`). Ziggy-brew's U29 selects the resulting commit and records it.
- GGNet's own contract applies: `AGENTS.md`, the gallery goldens under `tests/GGNet.Headless.Tests/Gallery/`, `-warnaserror`, and the hand-synced `BuilderExtensions.<Geom>.cs` overload families.
- To reproduce in ziggy-brew, run the simulation mode with `samples/simulation/four-states.yaml` and open the yellow fermenter. This needs ziggy-brew's simulation Task landed; until then it is uncommitted on ziggy-brew's `main` working tree.
