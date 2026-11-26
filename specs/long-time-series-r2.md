# Long time series (revision 2)

## Why this document exists

This spec settles what GGNet builds so that charts over long, densely sampled time series stay
usable. It reconciles `inputs/long-time-series-handoff.md` (written by ziggy-brew's simulation
Task session on 2026-11-26 for its runbook unit U29, "Charts over long batches") with the code at
`5dfcab8` and with the engineer's rulings of 2026-11-26.

This is revision 2. It supersedes `specs/long-time-series.md`, which stays as bound on 2026-11-26,
after the independent audit of 2026-11-27 and the engineer's four rulings on it (R-5 to R-8 under
[Rulings at binding](#rulings-at-binding)). It differs from revision 1 in exactly these places:
the dodging exception in §3, the clips of the pan margin in §4, the crosshair label in §5, one more
test that may be rewritten under Constraints, and the corrected premise about the API snapshot.
The acceptance criteria and their IDs are unchanged.

It is bound by `plan/long-time-series/task-plan.md` and immutable from then on. Changed intent or
a falsified premise supersedes it.

## Outcome

A `Plot` over a 30-day, one-point-per-minute series (about 43,200 points per layer) produces
output whose size follows the panel's width in pixels and the number of state changes, not the
number of points:

- a line, area or ribbon sends at most a few vertices per pixel column of its panel;
- on/off state sends one rectangle per run, not one per sample;
- bar shaping time grows linearly with the number of bars;
- an `Instant` axis places its breaks on calendar boundaries in a named time zone and labels them
  to suit the span shown.

Readings, small charts and the gallery goldens are unchanged. The costs before and after are
measured and recorded in the repository.

### Motivating use

ziggy-brew's Portal draws four `Plot`s per fermenter (an overview with three panels and three
detail plots, each 700 to 720 px wide) from one per-minute source on an `Instant` x axis: ten line
layers in total, and a panel of two dodged `Geom_Bar` layers for cooling and heating
(`y = on ? ±1 : 0`, `InspectPolicy.Containing`). Every telemetry snapshot refreshes each plot.
With a batch pitched 30 days earlier the browser tab froze; the server stayed idle. Five days
(about 7,200 points) stays interactive.

## Scope

### 1. Measurement

- A deterministic harness in `tests/GGNet.Headless.Tests` rebuilds the Portal's four plot
  specifications from generated data: one point per minute, 7,200 and 43,200 points, with a relay
  duty cycle for the bars (runs of several minutes on, longer runs off).
- It renders through `GGNet.Headless` (`AsStringAsync`) and records, per plot and per size: the
  time of one render pass, split into train and shape time where the pipeline allows; the SVG
  size in bytes; the number of path vertices; the number of `<rect>` elements.
- It also runs the temperature detail plot without its bar panel, to separate bar cost from path
  cost.
- The harness does not run in the default `dotnet test` gate; an environment variable turns it on
  (the precedent is `GGNET_E2E`). Its numbers are written to a Markdown file in the repository,
  once on the tree before any other change of this spec and once on the final tree.

### 2. Linear bar shaping

- `Geom_Bar` finds the bar for an x value in time that does not grow with the number of bars
  already seen. Output is unchanged, byte for byte.
- A zero-height bar still emits its rectangle (ruling R-3).

### 3. On/off state as runs

- `Geom_Bar` gains one option, on all four overloads, that draws runs: consecutive samples of the
  same series (same fill) with the same value become one rectangle, from the first sample's left
  edge to the last sample's right edge, where each sample's extent is the one the bar would have
  had on its own.
- A run of zero-height samples is one zero-height rectangle, consistent with §2.
- Stacking and dodging keep their meaning: runs are formed after the position adjustment, per
  series. Under `Dodge`, samples merge only where a position holds a single bar: a run for one of
  several side-by-side bars would paint over its neighbours (R-6).
- Readings are unaffected. `InspectPolicy.Containing` and the sampled policies read the
  per-sample source exactly as without the option.
- Per-item handlers and tooltips on a run act for the run's first sample. The docs say so.
- Without the option, `Geom_Bar` output is unchanged.

### 4. Line thinning

- Thinning is automatic and has no public parameter (ruling R-1). It applies to the paths drawn by
  `Geom_Line`, and to the outlines drawn by `Geom_Area` and `Geom_Ribbon`, in Cartesian
  coordinates.
- It applies only where a series has more points in a pixel column than the bound allows. Below
  that, output is byte-identical to today's.
- For each pixel column of the panel's plot area it keeps the first and last point and the points
  with the minimum and maximum y (for an area or ribbon: the extremes of both edges). Peaks and
  threshold crossings therefore survive at pixel resolution.
- A NaN pen lift (`piecewise`) still breaks the line.
- Points outside the drawn extent are dropped, keeping one neighbour on each side so the line runs
  to the edge.
- The drawn extent is the view window. Under `RenderMode.Interactive` with `Pan` it is the view
  window plus a margin on each side, so that a drag preview, which moves the committed frame,
  does not show a blank edge. The margin is a calibration value, at least one window width. For
  the margin to be seen, the marks' own clips on such a plot are wider than the plot area by the
  same margin; the panel's stationary clip still bounds what is shown (R-5).
- It is recomputed on every render pass, so every committed view and every refresh is thinned for
  the view it shows.
- Readings, the crosshair's sample markers, keyboard stepping and scale training use the
  full-resolution source, as today.
- Per-point hit targets (a line with `onclick`, `onmouseover` or a tooltip draws one circle per
  point) are not thinned by this spec. See Out of scope.

### 5. Time axis

- `Scale_X_Instant` gains a `timezone:` parameter (a tzdb id). When it is not given, the zone is
  that of the supplied `InstantFormatter`, else UTC.
- Breaks fall on calendar boundaries in that zone, chosen from a fixed ladder so that the view
  holds a readable number of them: 1, 5 and 15 minutes; 1, 3 and 6 hours; 1 day; 1 week. A span
  too short or too long for the ladder falls back to the numeric breaks used today.
- Breaks are computed in local time and converted, so they stay on local boundaries across a
  daylight-saving transition: a day break is at local midnight on both sides of it, and hour
  breaks follow the local clock.
- Labels follow the span when no `formatter:` is given: times of day while the breaks are finer
  than a day, dates when they are a day or coarser.
- When the breaks are finer than a day and the view crosses a local midnight, the axis also
  carries a date tier, using the title row `DateTimePosition` already draws.
- An explicit `formatter:` keeps today's behaviour for labels: every break is labelled by it and
  no date tier is added.
- The crosshair's x label (`Label`) follows the scale's zone: with `timezone:` and no `formatter:`
  it reads `H:mm:ss` in the named zone. With a `formatter:`, or with neither, it is unchanged (R-7).

### 6. Surface and documentation

- The public API snapshot gains only the run option on `Geom_Bar` and `timezone:` on
  `Scale_X_Instant`.
- `README.md`, `skills/ggnet` (geoms and scales references, examples where they apply), and the
  scoped guides that describe the affected behaviour (DSL, rendering) say what is thinned, when,
  what is not, how runs are drawn and read, and how the time axis chooses breaks and labels.

## Out of scope

- Any change in ziggy-brew. Its U29 adopts the resulting commit, sets the run option, and
  throttles its own redraws.
- Incremental training or shaping across refreshes. Each refresh still visits the whole source;
  the handoff lists this as awareness only.
- Thinning in the host, or exposing the panel's pixel width to it (ruling R-1).
- A new interval geom (ruling R-2).
- Thinning of `Geom_Point`, of per-point hit targets, and of any geom other than the three named
  in §4; thinning under polar coordinates.
- Dropping zero-height bars (ruling R-3).
- The same linear-search pattern in `Geom_ErrorBar` (`src/GGNet/Geoms/ErrorBar/ErrorBar.cs`).
- Timing the browser. The handoff marks it optional; this spec's acceptance is on output size and
  server-side time. How long a browser stays busy with the new output is observed by U29 in the
  Portal.
- The `LocalDateTime` and discrete date axes (`DateTimePosition`, `DiscreteDates`).
- The out-of-range `Instant` view of register row D-07.
- Changing dependency versions.

## Constraints

- Repository contract: `AGENTS.md` and the scoped guides. In particular: numbers reach SVG only
  through `SvgFormat` or invariant formatting (`CA1305`); switches over the unions stay
  exhaustive; new public surface carries `///` docs; production comments follow the comment
  policy; a calibration value is marked `TODO: calibration`.
- The gallery goldens under `tests/GGNet.Headless.Tests/Gallery/` do not move. A golden that would
  move is a decision for the engineer, not a re-pin.
- A new parameter on `Geom_Bar` goes on every overload of the family, with the same name, default,
  position and `<param>` text (`OverloadConsistencyTests`, `BuilderForwardingTests`).
- The API snapshot (`tests/GGNet.Headless.Tests/Api/PublicApiTests.GGNet.verified.txt`) lists
  exported types, not signatures, so it does not move for this surface. The two changed signatures
  are pinned by a test of their full parameter lists (R-8).
- Existing tests are not weakened. A test that pins `Instant` break positions which this spec
  changes by design is rewritten to the behaviour stated in §5 and named in the plan. So is the
  one component case that pins the marks' inner clip as equal to the panel's
  (`PreviewClippingTests`), to the behaviour stated in §4.
- New behavioural tests are seen failing before they pass.
- No commits, staging or history changes by the agent (`AGENTS.md`).

## Verified premises

Checked against `main` at `5dfcab8` on 2026-11-26.

| Premise | Where |
|---|---|
| Train and shape visit every source item on every pass, whatever the view | `Geom.Train()` and `Geom.Shape()` in `src/GGNet/Geoms/Geom.cs`; `PlotContext.Render` in `src/GGNet/PlotContext.cs` |
| A line is one `Shapes.Path` per (colour, line type) holding every mapped point; the view is applied by the panel's clip only | `Line.Shape` in `src/GGNet/Geoms/Line/Line.cs`; `clip-path` in `src/GGNet/Components/Panel.razor` |
| A path becomes one `M`/`L` string with one segment per point; an area becomes one closed outline with two vertices per point | `ComposePath`, `ComposeArea` in `src/GGNet/Scene/ShapeComposer.cs` |
| Composition receives the panel's coordinate projection and plot-area zone, so pixel columns are known there and not earlier: shaping runs before positions are committed | `ShapeComposer.Compose(geoms, coord, zone)`; the order `Shape(); CommitPositions();` in `PlotContext.Render` |
| `Bar.Shape` searches its bar list linearly for an equal x, once per item | `src/GGNet/Geoms/Bar/Bar.cs`, `Shape(T item)` |
| `Dodge` and `Stack` add a rectangle for every sample, zero-height or not; the default stroke width is 0 | `Dodge()`, `Stack()` in `Bar.cs`; `strokeWidth = 0.0` in `src/GGNet/BuilderExtensions.Bar.cs` |
| Bar readings are built from the source, not from rectangles | `Bar.InspectSeries` (`Included()`) in `Bar.cs`; `src/GGNet/Readings/` |
| `Geom_Bar`, `Geom_Line` and `Geom_Area` have 4 public overloads each; `Geom_Ribbon` has 6 | `src/GGNet/BuilderExtensions.{Bar,Line,Area,Ribbon}.cs` |
| `Instant` breaks come from `Wilkinson.Extended(Instant, Instant)`, which works on Unix seconds scaled to seconds, minutes, hours, days or weeks with no time zone; one formatter labels every span; the default is `H:mm:ss` in UTC | `src/GGNet/Scales/InstantPosition.cs`, `src/GGNet/Scales/Common/Wilkinson.cs` |
| `InstantFormatter` holds its zone privately; `Scale_X_Instant` takes `start`, `end`, `formatter` | `src/GGNet/Formats/InstantFormatter.cs`, `src/GGNet/BuilderExtensions.cs` |
| A position scale can carry a second label tier (`Titles`), which layout and the panel already measure and draw; `DateTimePosition` fills it with one date per day | `src/GGNet/Scales/DateTimePosition.cs`, `src/GGNet/PlotContext.cs` (`MeasureAxes`), `src/GGNet/Layout/PanelLayout.cs` |
| No gallery golden uses an `Instant` axis, and the densest golden path has 255 line segments (`DensityArea`), so neither §4 nor §5 reaches a golden | `tests/GGNet.Headless.Tests/GalleryTests.cs`, `Gallery/*.verified.svg` |
| `ViewChanged` is raised once per committed change and carries the windows in data units, not the panel's pixel width | `src/GGNet/Components/Plot.razor.cs`, `src/GGNet/ViewChange.cs` |
| The headless test project sees GGNet's internals | `InternalsVisibleTo` in `src/GGNet/GGNet.csproj` |
| One test class is selected with `dotnet test --project tests/GGNet.Headless.Tests --filter-class "*<Class>"` | run on 2026-11-26: `*SortedBufferTests`, 10 passed |

Not verified here, recorded as assumptions in the plan: the handoff's observations of the Portal
(the frozen tab, the 0.7 s history response, the Portal's exact plot specifications), which live
in ziggy-brew.

## Rulings at binding

Ruled by the engineer on 2026-11-26 (R-1 to R-4) and on 2026-11-27 (R-5 to R-8). The plan's
Decisions section carries the same rulings.

| ID | Question | Ruling |
|---|---|---|
| R-1 | Where thinning lives and how it turns on | In GGNet, automatic above a pixel-derived bound, no public parameter |
| R-2 | On/off state as intervals | A run option on `Geom_Bar` over the per-sample source; no new geom |
| R-3 | Zero-height bars | Still emitted; no behaviour change |
| R-4 | Independent audit | One, after the local gates pass on the finished tree and before the commit to main |
| R-5 | Audit FINDING-01: the pan margin is drawn but clipped away | Make it visible: widen the marks' own clips on a plot with `Interactivity`; the one component case that pins them is rewritten |
| R-6 | Audit FINDING-05: runs under `Dodge` with several bars at a position | The exception is ratified: such bars are not merged |
| R-7 | Audit FINDING-09: the crosshair's x label with `timezone:` and no `formatter:` | It follows the named zone |
| R-8 | Audit FINDING-10: ACCEPTANCE-14 asks for a change in a snapshot that cannot show it | Accepted exception for that wording; a test of the full parameter lists stands in its place |

## Acceptance criteria

`W` is the width in pixels of a panel's plot area. "The long series" is the harness's 43,200-point
series; "the Portal plots" are the harness's four plot specifications.

| Criterion | Falsifiable condition |
|---|---|
| ACCEPTANCE-01 | The harness exists, is deterministic (two runs give the same sizes and counts), stays out of the default test gate, and its results file holds, for each Portal plot at 7,200 and 43,200 points and for the temperature detail plot without bars: render time (train and shape where separable), SVG bytes, path vertices and `<rect>` count, on the tree before any other change and on the final tree. |
| ACCEPTANCE-02 | Bar shaping is linear: in the harness, shaping the bar panel at 43,200 points takes at most 12 times as long as at 7,200 (six times the points; the quadratic baseline is recorded for comparison), and `Geom_Bar` output without the run option is byte-identical before and after. |
| ACCEPTANCE-03 | Runs: with the run option, the long duty-cycle series draws exactly one `<rect>` per run per series, and fewer than 1,000 in total; each run's rectangle spans from its first sample's left edge to its last sample's right edge. |
| ACCEPTANCE-04 | Readings under runs: for cursor positions inside an on run, inside an off run, on a run boundary and outside the data, `InspectPolicy.Containing` and `InspectPolicy.Step` readings are equal with and without the run option. |
| ACCEPTANCE-05 | Bounded lines: for the full view, a 2-day view and a 1-hour view of the long series, each line path has at most `4·W + 4` vertices, and each area or ribbon outline at most `8·W + 8`. |
| ACCEPTANCE-06 | Shape preserved: in each of those views the thinned path's minimum and maximum y over the window equal the source's over the window, a NaN pen lift still splits the path, and the path reaches both edges of the window when data exists beyond them. |
| ACCEPTANCE-07 | Small series untouched: a series under the bound renders byte-identically before and after, and every gallery golden is unchanged. |
| ACCEPTANCE-08 | Pan margin: under `RenderMode.Interactive` with `Pan`, a zoomed view of the long series draws points covering at least one window width beyond each edge of the window (where data exists), and none further than the margin plus one neighbour. |
| ACCEPTANCE-09 | Readings unchanged by thinning: on the long series, readings, sample-marker positions and keyboard steps at a set of cursor positions are equal to those computed from the source directly. |
| ACCEPTANCE-10 | Calendar breaks: in `Europe/Stockholm`, views of 2 hours, 2 days and 30 days give breaks that all fall on local boundaries of one ladder unit (for example 15 minutes, 6 hours, 1 week or 1 day) and number between 3 and 10. |
| ACCEPTANCE-11 | Daylight saving: on 2026-10-25 and 2027-03-28 in `Europe/Stockholm`, day breaks are at local midnight on both sides of the transition and hour-ladder breaks are at local clock boundaries, with no duplicate or missing break position. |
| ACCEPTANCE-12 | Labels follow the span: without `formatter:`, the 2-hour view labels times of day, the 30-day view labels dates, and the 2-day view labels times of day with a date tier naming each day; a view inside one local day has no date tier. |
| ACCEPTANCE-13 | Fixed formatter kept: with an explicit `formatter:`, every break label is that formatter's text and there is no date tier. |
| ACCEPTANCE-14 | Surface and docs: the API snapshot gains exactly the run option on the four `Geom_Bar` overloads and `timezone:` on `Scale_X_Instant`; `OverloadConsistencyTests` and `BuilderForwardingTests` pass; `README.md`, `skills/ggnet` and the affected scoped guides describe §3, §4 and §5 as built. |
| ACCEPTANCE-15 | Gates on the final tree: `dotnet build GGNet.slnx -warnaserror`, `dotnet test GGNet.slnx`, both `dotnet format` checks, and `GGNET_E2E=1 dotnet test --project tests/GGNet.E2ETests` with every browser case executed. |
| ACCEPTANCE-16 | End result: on the final tree, the Portal plots at 43,200 points with the run option set have fewer than 1,000 `<rect>` elements in total and every line path within the bound of ACCEPTANCE-05, and the results file shows the SVG size of each plot against its baseline. |
