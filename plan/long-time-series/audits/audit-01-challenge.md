# Audit 01 challenge: long time series

Challenge of `audit-01.md` by the coordinating Task agent (Claude Fable, the author of the audited
state) on 2026-11-27, against the pinned state: `HEAD` `5dfcab8` plus the working tree of the
dispatch manifest. The auditor reported all 45 hashes unchanged at the start and end of its run. It
executed no .NET code; its probes were Python re-implementations of the branches it cites.

Ten findings. Nine are confirmed and one is a deliberate design that departs from the spec's
wording. Four need a ruling from the engineer before or beside their remediation.

## Dispositions

### FINDING-01 — confirmed

- Challenge evidence: `Panel.razor` wraps the marks in a stationary clipped group and, inside it,
  the translated `data-ggnet-pan` group. `Area.razor` clips its scene group, and every stroke and
  fill, with the same `-area` clip, from inside the translated group. A clip referenced from
  inside a translated group is evaluated in that group's coordinates, so it travels with the
  preview; the Blazor guide says so itself ("a clip path on a translated element travels with
  it"). The module's `#paintPan` sets only the translation. The margin's vertices are therefore in
  the markup and never visible.
- Corrected claim: the blank edge during a pan preview predates this Task (the full path was
  clipped the same way before). What this Task got wrong is the claim that the margin removes it,
  and a test (`ThinningViewTests`) that checks coordinates, not visibility.
- Consequence: spec §4's purpose for the margin is not met, although ACCEPTANCE-08 as worded
  (points drawn) is. The margin costs up to three times the vertices on an interactive plot for no
  visible gain.
- Action: `defer: needs-decision` → GATE-06. Making the margin visible means the inner clips must
  stop travelling on an interactive plot, which changes markup that
  `PreviewClippingTests.EachFacetKeepsThePreviewInsideItsOwnUntransformedClip` pins, and the
  spec forbids rewriting an existing test outside the `Instant` break cases.

### FINDING-02 — confirmed

- Challenge evidence: `PathThinner.Add` assigns a point to the outside column by its centre line
  alone, and `ComposePath` passes the plot-area edges unchanged. A crowded run within half a
  stroke width of the edge is reduced to one point although its stroke overlaps the plot.
- Consequence: a sliver of a thick line at the very edge of the plot can vanish. Narrow in
  practice (a run of more than four points all within half a stroke of the edge), but real.
- Action: `remediate → STEP-12`. The extent of a path is widened by its stroke width on each side.
  Verification: a fail-first composer case with the auditor's input, and the vertex-bound cases
  of ACCEPTANCE-05 unchanged.

### FINDING-03 — confirmed

- Challenge evidence: `ShapeComposer.Compose` sends every `Shapes.Path` and `Shapes.Area` through
  the thinner. `Geom_RidgeLine` and `Geom_Violin`-style geoms draw `Shapes.Area`; polar plots
  compose the same shapes. The spec's §4 names three geoms in Cartesian coordinates and its Out
  of scope excludes other geoms and polar coordinates. The plan's Material note records the wider
  reach as a choice of the author; it is not an engineer ruling.
- Consequence: charts outside the agreed surface can change when they are dense. No golden moved,
  because none is dense enough.
- Action: `remediate → STEP-13`. Thinning is limited to shapes drawn by `Geom_Line`, `Geom_Area`
  and `Geom_Ribbon` on a Cartesian plot (flipped included). Verification: fail-first cases that a
  dense polar line and a dense ridge line are written point for point.

### FINDING-04 — confirmed

- Challenge evidence: `Bar.Close` compares the previous and current bar rectangle by position in
  the stack and only when both bars hold the same number of rectangles. A series whose own
  rectangle is unchanged loses its run whenever another series appears or disappears at an x.
- Consequence: `runs:` under `Stack` can fall back to one rectangle per sample for a stable
  series, against spec §3 ("per series").
- Action: `remediate → STEP-14`. A rectangle continues the open run with the same fill, base and
  height, wherever it sits in the stack. Verification: a fail-first case with the auditor's
  mixed-sign input (one rectangle for the stable series).

### FINDING-05 — deliberate design

- Challenge evidence: the guard is intentional and documented (`<param name="runs">`, README,
  the plan's Material note). Merging one of several dodged bars is not geometrically possible
  without changing the picture: a run for the first slot would span from its first bar's slot to
  its last bar's slot and paint over the neighbouring slots of every bar between them.
- Corrected claim: not a defect in the drawing, but the spec's §3 says "per series" for dodging
  without this exception, and no engineer ruling carries it.
- Consequence: a single dodged layer with several series per x stays one rectangle per sample
  under `runs:`. The motivating use (two relays as two layers) is unaffected.
- Action: `defer: needs-decision` → GATE-07, to ratify the exception or rule another drawing.

### FINDING-06 — confirmed

- Challenge evidence: `CalendarBreaks.Of` steps minute and hour units in elapsed time from local
  midnight. In a zone whose clocks shift by half an hour (`Australia/Lord_Howe`), every hour break
  after the shift lands on the half hour.
- Action: `remediate → STEP-15`. Sub-day breaks are computed inside each interval of constant
  offset, on that interval's local clock. Verification: fail-first cases on both Lord Howe
  changes; the Stockholm cases unchanged.

### FINDING-07 — confirmed

- Challenge evidence: `AtStartOfDay` is called for the day after the view's last date, and for
  every date in `InstantPosition.Dates`. NodaTime throws `SkippedTimeException` for a date that
  does not exist in the zone (`Pacific/Apia`, 2011-12-30).
- Action: `remediate → STEP-15`. No date outside the view is asked for, and a date that does not
  exist gets no break and no title. Verification: fail-first cases in `Pacific/Apia` on
  2011-12-29 and across the skipped date.

### FINDING-08 — confirmed

- Challenge evidence: `date.PlusDays(1)` runs before the loop's exit test, and in `Dates`, so a
  view on 9999-12-31 asks for year 10000.
- Consequence: distinct from register row D-07 (a view beyond NodaTime's range): here the view is
  valid and the overflow is made by the new code.
- Action: `remediate → STEP-15`. Verification: a fail-first case for a view on 9999-12-31.

### FINDING-09 — confirmed

- Challenge evidence: the fallback formatter is built with the scale's zone and `Label` uses it.
  With `timezone:` and no `formatter:` the crosshair's x label is in the named zone; the spec says
  `Label` is unchanged. The plan's Material note names the change; no ruling covers it.
- Consequence: a spec departure. Following the spec literally would show UTC in the crosshair
  under an axis labelled in local time.
- Action: `defer: needs-decision` → GATE-08. Unruled, the spec holds and `Label` goes back to UTC.

### FINDING-10 — confirmed

- Challenge evidence: `PublicApiTests` snapshots exported type names. The spec's constraint and
  ACCEPTANCE-14 assume it sees signatures; that premise of the spec is false, and the plan marked
  the criterion satisfied on substitute evidence.
- Consequence: the criterion's snapshot half cannot be met as written, and nothing pins the two
  changed signatures as a whole.
- Action: `remediate → STEP-16` (a test that pins the full parameter lists of the four
  `Geom_Bar` overloads and of `Scale_X_Instant`), and `accepted gap → GATE-09`: an accepted
  exception for the snapshot wording of ACCEPTANCE-14, which only the engineer can give.

## Search for misses within the scope

- FINDING-11 — `InstantPosition.Commit` returns early when no breaks can be computed and leaves
  the previous pass's `Titles` (and breaks and labels) on the scale. The early return predates
  this Task for breaks and labels; the titles are new. Reached only when the view has no extent.
  Confidence: medium. Action: `remediate → STEP-15` (titles are reset before the early return).
- Checked and not raised: the closed outline of a thinned area (each edge keeps its own extremes
  and the crossing points at both ends, so the filled region is unchanged at pixel resolution);
  pen lifts; NaN projections (each forms its own run and is written as before); the dictionary
  lookup for bars with `-0.0` and NaN x.

## Cost of the confirmed set

Estimates. Five remediation steps (STEP-12 to STEP-16) with fail-first tests, up to two more if
GATE-06 and GATE-08 are ruled for a change, one full run of the local gates with the browser suite
(STEP-17). No re-audit is planned: the audit is not a bound acceptance requirement and each fix
carries a directed test. About one to two hours.
