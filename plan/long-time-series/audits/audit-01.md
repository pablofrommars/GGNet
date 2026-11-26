<!-- launched by audit-launch.cs: dispatch audit-01-dispatch.md sha256=8269ebb9333ecada3ba2e2b0941887627f5288ebc35aaaf8bd47f74ea6c446f9 auditor=codex model=gpt-6-astra resolved-model=gpt-6-astra sandbox=read-only -->
# Audit 01 — Long time series

## Scope and target state

Audited repository HEAD **`5dfcab840287d9c3a2a8de3016f778b6123a7c84` plus the uncommitted working tree**, identified by the complete SHA-256 manifest in section 10 of [audit-01-dispatch.md](/Users/pablo/source/GGNet/plan/long-time-series/audits/audit-01-dispatch.md).

HEAD matched the dispatch. All **45 manifest entries** matched their hashes at the beginning and end of inspection.

This audit was performed independently, without authorship of the implementation, plan, tests, or remediation. No files were created or changed, and no network access was used.

## Sources used

Normative sources:

- `specs/long-time-series.md`.
- `plan/long-time-series/task-plan.md`, including its Decisions, acceptance claims, and Material notes.
- `AGENTS.md`.
- Applicable sections of `.github/instructions/{csharp,dsl,rendering,blazor,testing,skill}.instructions.md`.
- `.github/instructions/troubleshooting.instructions.md` after a shell command failed.

Neutral reference:

- `inputs/long-time-series-handoff.md`.

Implementation and verification evidence:

- The manifest’s audited production files, new tests, measurement fixture, measurement results, and relevant README and skill-reference sections.
- Supporting geom, shape, coordinate, scale, reading-index, render-pipeline, and panel code.
- `GalleryTests.cs`, the 46 gallery SVGs, `PublicApiTests.cs`, and relevant overload-consistency checks.
- Locally installed NodaTime **3.3.7** XML documentation, matching `Directory.Packages.props`, for calendar-range and skipped-day behavior.

## Coverage and methods

I traced bar lookup and run formation, including stack cardinality, mixed signs, dodging, flipped placement, and reading-index construction. I inspected thinning, pen lifts, outline traversal, offscreen culling, coordinate projection, component clipping, and pan-preview transforms. I reviewed calendar selection, daylight-saving arithmetic, label formatting, date tiers, and representable-range boundaries.

I checked the new tests against their stated evidence claims. I also checked measurement arithmetic and fixture structure. The recorded 631 rectangles across the four final plots and the reported shaping ratios agree with the measurement table. The dictionary lookup and full-source reading-index paths support the corresponding implementation claims.

Executed verification consisted of:

- Read-only source inspection and `git rev-parse HEAD`.
- SHA-256 verification of all manifest entries, twice.
- In-memory XML parsing of all 46 gallery SVGs: 54 paths; the largest contained 256 `M`/`L` vertices.
- In-memory Python probes reproducing relevant thinning and stack-merging branches.
- Local Python `zoneinfo` calculations checking Lord Howe’s half-hour transitions and Apia’s skipped date.

The Python probes were independent algorithm checks, **not execution of the C# implementation**. No .NET build, test, format, measurement, or browser run was executed; those workflows can write files. An initial shell here-document was blocked before execution because the shell attempted to create a temporary file. Subsequent probes used inline commands.

The pre-change modified files, original test logs, baseline SVG dumps, consuming project, and engineer conversation were unavailable. Consequently, historical byte identity, fail-first observations, mutation results, timings, and gate completion remain author-reported claims. Parsing the gallery files does not establish that current rendering reproduces them. No browser raster comparison was performed, and this audit does not establish general correctness for all non-finite coordinates or non-monotonic outlines.

## Overall assessment

The implementation plausibly delivers substantial output reduction for the supplied Cartesian, Stockholm-based fixture. However, the inspected state has material integration and correctness defects, and several departures from the bound contract. In particular, generated preview margins remain clipped, valid calendar inputs can fail, and run merging does not consistently operate per series. The evidence does not support treating every acceptance row as fully established.

## FINDING-01 — Inner clipping prevents the pan margin from filling newly exposed edges

**Claim:** The extra geometry generated for interactive previews cannot fulfill the specified purpose of preventing blank edges during a drag.

**Evidence:** [Area.razor.cs:27](/Users/pablo/source/GGNet/src/GGNet/Components/Area.razor.cs:27) supplies one plot-area width of margin. However, `Area.razor:20` clips the entire scene to the original plot area, and `Area.razor:120–126` applies that clip again to each stroke. `Panel.razor:154–156` nests these clips inside the translated `data-ggnet-pan` group. `Panel.razor.js:1209–1214` translates that group without removing or compensating its inner clips.

For a plot spanning `[0,100]`, translating the marks by `+20` also translates their inner clipping region to `[20,120]`. Its intersection with the stationary outer clip is `[20,100]`; geometry generated for the left margin cannot fill `[0,20]`.

`ThinningViewTests.cs:46–61` checks coordinates in the path string, not visibility after transformation and clipping.

**Affected surface:** Interactive line, area, and ribbon previews; spec §4 and the intended behavior behind ACCEPTANCE-08.

**Consequence:** Blank strips remain during pan previews despite the extra geometry. The existing margin test can pass while the user-visible behavior fails.

**Confidence:** **high**, based on the nested SVG clipping structure and the actual transform target. Browser rendering was not executed.

## FINDING-02 — Offscreen culling can delete a stroke that visibly overlaps the plot

**Claim:** Culling by vertex x alone does not preserve visible stroke geometry near a clip boundary.

**Evidence:** [PathThinner.cs:22](/Users/pablo/source/GGNet/src/GGNet/Scene/PathThinner.cs:22) assigns every point left or right of the extent to an outside bucket. Lines 78–88 reduce an entirely outside run longer than four points to its last point. `ShapeComposer.cs:164` supplies only the extent, without accounting for `StrokeWidth`.

A concrete screen-space input is:

```text
Plot extent: x = 0…100
Stroke width: 4
Points: (-1,10), (-1,30), (-1,50), (-1,70), (-1,90)
```

The original vertical stroke overlaps the plot over `x = 0…1`, between `y = 10…90`. The thinning branch emits only `M -1 90`, which has no line segment. An in-memory reproduction confirmed this reduction.

**Affected surface:** Cartesian `Geom_Line` output near explicit limits or view boundaries.

**Consequence:** Visible data disappears at the edge. The existing culling tests inspect retained vertices and do not test stroke coverage.

**Confidence:** **high**, from a concrete branch-level counterexample and stroke geometry.

## FINDING-03 — Thinning reaches explicitly excluded coordinate systems and geoms

**Claim:** The implementation applies thinning beyond the scope authorized by the bound spec.

**Evidence:** The spec limits thinning to Cartesian `Geom_Line`, `Geom_Area`, and `Geom_Ribbon` (`specs/long-time-series.md:75–77`) and explicitly excludes other geoms and polar thinning (`130–131`).

[ShapeComposer.cs:28](/Users/pablo/source/GGNet/src/GGNet/Scene/ShapeComposer.cs:28) routes every `Shapes.Area`, and line 29 every `Shapes.Path`, through thinning without checking the originating geom or coordinate system. `Geom_RidgeLine` produces `Shapes.Area` instances (`Geoms/RidgeLine/RidgeLine.cs:93–129`). The geom base permits polar coordinates (`Geoms/Geom.cs:58`).

The plan’s Material note at line 123 explicitly states that thinning applies to polar plots. This is an author choice, not one of DECISION-02 through DECISION-05.

**Affected surface:** Polar paths and outlines, and `Geom_RidgeLine`.

**Consequence:** Existing charts outside the agreed change surface can have their geometry altered automatically. The new thinning tests do not cover those surfaces.

**Confidence:** **high**, based on unconditional dispatch and explicit normative exclusions.

## FINDING-04 — Changes in stack cardinality split an otherwise unchanged series into sample rectangles

**Claim:** Stacked run merging is coupled to the whole stack’s cardinality rather than operating independently per series.

**Evidence:** [Bar.cs:253](/Users/pablo/source/GGNet/src/GGNet/Geoms/Bar/Bar.cs:253) permits matching only when `current.Count == open.Count`. Otherwise, lines 270–275 emit every open run.

Consider series A with value `-1` at every x and series B with value `+1` only at alternate x values. A’s adjusted base, height, fill, and value remain unchanged: positive B does not affect the negative stack. Nevertheless, the changing stack count closes A’s run at every sample.

An in-memory reproduction for six x positions produced six A rectangles instead of one. The same condition persists for a long series. `BarRunTests.StackedSeriesMergePerSeriesAndBreakWhereEitherChanges` keeps stack cardinality fixed and cannot detect this.

**Affected surface:** `Geom_Bar(runs: true, position: Stack)`, including mixed-sign series.

**Consequence:** A stable series can retain one rectangle per sample, defeating the per-series run contract in spec §3 and the intended output-size reduction.

**Confidence:** **high**, from the explicit count gate and a concrete mixed-sign example.

## FINDING-05 — Multi-series Dodge disables the promised run behavior

**Claim:** `runs: true` does not form runs for dodged series sharing an x position, contrary to the bound scope.

**Evidence:** [Bar.cs:372](/Users/pablo/source/GGNet/src/GGNet/Geoms/Bar/Bar.cs:372) marks dodged rectangles mergeable only when `n == 1`. `Close()` requires both rectangles to be mergeable. `BarRunTests.cs:131–151` explicitly expects four rectangles for two unchanged series at two successive x positions.

The spec requires runs after position adjustment, per series (`specs/long-time-series.md:61–67`), without this exception. The exception appears in implementation documentation and the plan’s Material note at line 121, but not in an engineer Decision. The harness avoids it by placing the two relays in separate geom layers (`LongSeries.cs:88–94`).

**Affected surface:** A single dodged bar layer containing multiple series per x.

**Consequence:** Such charts remain proportional to sample count despite opting into runs. Passing the supplied relay fixture does not establish the broader promised Dodge behavior.

**Confidence:** **high**, based on the guard and a test that explicitly pins the exception.

## FINDING-06 — Hour breaks leave local-hour boundaries after half-hour DST changes

**Claim:** Elapsed-hour stepping does not implement local-calendar hour breaks in every accepted time zone.

**Evidence:** [CalendarBreaks.cs:68](/Users/pablo/source/GGNet/src/GGNet/Scales/Common/CalendarBreaks.cs:68) obtains local midnights but lines 69–73 advance by elapsed `Duration` for hour and smaller units.

For a seven-hour view beginning at local midnight on **2026-04-05 in `Australia/Lord_Howe`**, the selected unit is one hour. The sequence becomes:

```text
00:00, 01:00, 01:30, 02:30, 03:30, …
```

Local `02:00`, `03:00`, and subsequent hour boundaries exist but are missed. The spring transition similarly produces `02:30, 03:30, …`. Local `zoneinfo` calculations confirmed these offset changes and elapsed-time sequences.

`InstantAxisTests` exercises Stockholm’s whole-hour transitions only.

**Affected surface:** `Scale_X_Instant(timezone: ...)`, also when the zone is inherited from `InstantFormatter`.

**Consequence:** Ticks violate the local-boundary promise in spec §5, the public parameter documentation, and README.

**Confidence:** **high**, from the stepping algorithm and verified local transition arithmetic; the C# implementation was not executed.

## FINDING-07 — A skipped calendar date can abort rendering even when it is outside the view

**Claim:** Calendar generation assumes every adjacent local date exists.

**Evidence:** [CalendarBreaks.cs:68](/Users/pablo/source/GGNet/src/GGNet/Scales/Common/CalendarBreaks.cs:68) unconditionally calls `AtStartOfDay(date.PlusDays(1))` for sub-day units. Lines 48 and 77 also traverse dates without handling skipped days. `InstantPosition.Dates`, lines 107–110, makes the same assumption.

NodaTime 3.3.7 documents that `AtStartOfDay` throws `SkippedTimeException` when an entire date is skipped. `Pacific/Apia` skipped **2011-12-30**.

A two-hour view wholly within **2011-12-29**, such as local noon through 14:00, selects 15-minute breaks but still requests the start of December 30 and throws. The view itself contains only valid instants.

**Affected surface:** Instant axes in zones with whole-day transitions.

**Consequence:** A valid chart fails to render instead of producing calendar breaks. An explicit formatter does not bypass calendar generation.

**Confidence:** **high**, based on the unconditional call, the dependency’s documented exception contract, and the locally checked skipped date.

## FINDING-08 — Calendar iteration exceeds NodaTime’s range for valid terminal-date views

**Claim:** Valid input bounds near NodaTime’s maximum date can cause out-of-range calendar arithmetic.

**Evidence:** For a UTC view from **9999-12-31 12:00 to 14:00**, the ladder selects 15 minutes. [CalendarBreaks.cs:68](/Users/pablo/source/GGNet/src/GGNet/Scales/Common/CalendarBreaks.cs:68) then evaluates `date.PlusDays(1)`, requiring year 10000 before emitting breaks.

The day/week branch also advances unconditionally at line 77 before the next termination check. `InstantPosition.cs:110` independently requests the following date when constructing titles.

NodaTime documents `Instant.MaxValue` as `9999-12-31T23:59:59.999999999Z`; both example bounds are representable.

**Affected surface:** Instant scales near the supported upper calendar boundary.

**Consequence:** Rendering throws for valid input. This is distinct from the explicitly excluded out-of-range view issue: the implementation creates the out-of-range value internally.

**Confidence:** **high**, from the concrete valid bounds and unconditional date increment.

## FINDING-09 — The new time zone changes the crosshair label despite an explicit preservation requirement

**Claim:** The crosshair’s `Label` behavior is not preserved when `timezone:` is supplied without a formatter.

**Evidence:** The spec explicitly states, “The crosshair’s x label (`Label`) is unchanged” (`specs/long-time-series.md:112`).

[InstantPosition.cs:30](/Users/pablo/source/GGNet/src/GGNet/Scales/InstantPosition.cs:30) constructs the fallback formatter with `calendar.Id`; line 128 uses that formatter for `Label`. Thus, supplying `timezone: "Europe/Stockholm"` changes an unformatted crosshair label from UTC to Stockholm time.

The plan acknowledges this change at line 128, but no engineer Decision supersedes the preservation requirement. `InstantAxisTests` checks break labels and titles, not `Label`.

**Affected surface:** Crosshair x labels on Instant axes using the new time-zone option.

**Consequence:** An option specified for calendar breaks also changes a separately protected inspection surface.

**Confidence:** **high**, from the formatter assignment, `Label` implementation, and explicit spec requirement.

## FINDING-10 — The API-snapshot acceptance claim is not established by the replacement evidence

**Claim:** ACCEPTANCE-14 is marked satisfied without a signature snapshot or equivalent check establishing exactly the permitted API changes.

**Evidence:** [PublicApiTests.cs:7](/Users/pablo/source/GGNet/tests/GGNet.Headless.Tests/PublicApiTests.cs:7) snapshots exported type names only. It cannot observe added parameters, changed defaults, or new methods on existing types.

The plan at line 122 treats the unchanged type snapshot as satisfying the signature requirement and substitutes overload consistency and behavioral tests. However, `OverloadConsistencyTests.cs:12–17` compares families with multiple overloads; it does not pin a historical signature and excludes the single `Scale_X_Instant` method. `BarRunTests.cs:213–224` checks overload count and the presence of `runs`, not the complete permitted API delta.

The bound spec requires the snapshot to gain exactly `runs` on the four bar overloads and `timezone` on `Scale_X_Instant` (`specs/long-time-series.md:215`).

**Affected surface:** Public API verification and the plan’s acceptance status.

**Consequence:** The asserted “exactly these signature changes” guarantee is unverified. An unchanged exported-type snapshot cannot establish it.

**Confidence:** **high**, based on the inspected snapshot implementation, consistency-test selection, and explicit acceptance contract.