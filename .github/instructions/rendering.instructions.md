---
applyTo: "src/GGNet/Rendering/**,src/GGNet/Scene/**,src/GGNet/Shapes/**,src/GGNet/Buffers/**,src/GGNet/Components/SvgFormat.cs,src/GGNet.Headless/**"
---

# Rendering & Goldens Guide

Scope: the SVG rendering pipeline, the invariant-culture serialization boundary, headless export, and the byte-pinned gallery goldens. Assumes [csharp.instructions.md](./csharp.instructions.md) applies. This is where GGNet's correctness is *pinned* — small changes here ripple into 40+ snapshot files, so read this before touching anything that emits markup.

---

## 1. Two-Stage Pipeline: Compose in C#, Emit in Razor

1. **Compose** — `Scene/ShapeComposer.Compose` walks the geom layers and projects them from data space to screen space, producing `ScreenPrimitive`s. **All projection and annotation-label geometry lives here.** It uses a pooled `StringBuilder` (`Microsoft.Extensions.ObjectPool`) to build path `d` strings without per-shape allocation.
2. **Emit** — the `Area` component (`Components/Area.razor`) is a **dumb walker** over the composed `ScreenPrimitive`s: an exhaustive `switch` that maps each variant to an SVG element. It contains no geometry.

Paths and area outlines are thinned in the composer, because that is the first place a pixel column is known. It applies to the shapes of geoms that ask for it (`IGeom.Thinned`: `Geom_Line`, `Geom_Area`, `Geom_Ribbon`) on a Cartesian plot, flipped or not; every other shape, and every shape of a polar plot, is written point for point. `Scene/PathThinner` writes the vertices of a `Path` or of each edge of an `Area`, and where more than four consecutive points project into one pixel column it keeps the first, lowest, highest and last. Everything left of the drawn extent counts as one column and everything right of it as another, and a crowded one keeps only the point next to the extent. The extent is the plot-area zone widened by the `margin` argument of `Compose`, and for a path by its stroke width as well, so a stroke that still overlaps the plot is never dropped. `Area.razor.cs` sets the margin to `PreviewMargin.Extent` plot-area widths on a plot with `Interactivity`, so that a pan preview has marks to show. A run of four points or fewer is written exactly as it always was, which is why the goldens do not move; a change that thins shorter runs moves them. Shaping still visits every source item on every pass.

An `Area` shape may leave two things to the composer, because both depend on the panel as it is when the scene is composed. With `PanelEdge` its lower outline is the lower bound of the coord's y range, not the stored `ymin`, so the fill meets the panel's edge under any view window; on a Cartesian plot it reaches the `margin` further, which is what a pan preview uncovers. With `FillOpacityBottom` its `ScreenFill` carries the zone's top and bottom, and the walker writes a `userSpaceOnUse` `linearGradient` in a `<defs>` beside the path, with an id built from the panel's clip id and the primitive's index in the scene. Without either, the markup is what it always was.

Keep the split: never compute coordinates in a component, never emit SVG from the composer. `Shapes/` holds data-space `internal readonly record struct` shapes (`Circle`, `Line`, `Path`, `Polygon`, `MultiPolygon`, …) implementing `IShape`; `Scene/` holds their screen-space `ScreenPrimitive` counterparts. `Buffers/SortedBuffer<T>` retains an ordered contiguous prefix and promotes once per clear cycle to a ranked AVL tree when insertion requires an interior position — a data-structure helper, **not** an SVG writer.

Both `Shape` (data) and `ScreenPrimitive` (screen) are closed **`union`** types — the walker's `switch` has no discard arm, so adding a primitive is a compile error until every walker handles it (`CS8509` = error; see the C# guide §6).

`Coords/CoordinateSystem.cs` is the closed reference hierarchy for Cartesian and polar projection. A panel owns its measured instance: `Measure` updates the state subsequently used by `Project`, `Unproject` and `ComposeGrid`. Retain that lifetime and reference behavior when changing coordinate dispatch; the public `ICoord` component contract remains separate.

---

## 2. The Invariant-Culture Choke Point

Culture-sensitive numeric formatting produces broken SVG on comma-decimal locales, and `CA1305` is elevated to **error**. Every numeric SVG attribute flows through a single helper, `Components/SvgFormat.cs`:

```csharp
public static string Num(double value)             => value.ToString(CultureInfo.InvariantCulture);
public static string Num(int value)                => value.ToString(CultureInfo.InvariantCulture);
public static string Attr(FormattableString value) => FormattableString.Invariant(value);
```

**Rules:**

- In `.razor` markup, every numeric attribute goes through `@Num(...)` or `@Attr($"...")` — e.g. `transform=@Attr($"translate({circle.X}, {circle.Y})")`, `viewBox=@Attr(...)`. Never interpolate a raw `double`/`int` into markup; it would format under the ambient culture.
- In C# that emits SVG text directly, use `sb.Append(CultureInfo.InvariantCulture, $"…")`, `value.ToString(CultureInfo.InvariantCulture)`, or NodaTime patterns built with `CreateWithInvariantCulture`.
- **Geometry is always invariant.** Only *label text* may be localized, and only through an explicit `IFormatter<T>` passed via a `formatter:` parameter (§5) — this is the layout/paint numeric boundary.

---

## 3. Headless Export (`GGNet.Headless`)

`IPlotContextExtensions` exposes the pure-SVG export surface:

- `AsStringAsync(selfContained = false)` — renders to a `StringWriter`. When `selfContained` is `true`, it injects `<style>…</style>` (from `ThemeCss.SelfContained(theme)`) right after the opening `<svg>` tag so the file renders standalone; off by default because app-hosted output is styled by the app's stylesheet.
- `SaveAsync(path, selfContained = false)` — writes `AsStringAsync` output to a file.

`ThemeCss.SelfContained` loads the embedded theme, re-roots `.ggnet` selectors onto `svg` (`css.Replace(".ggnet", "svg")`), and throws `GGNetUserException` for an unbundled theme.

Rendering without a browser is two stages: **render, then extract.**

`Host` builds an empty `ServiceCollection` once and creates a fresh `HtmlRenderer` **per export** (Blazor renderers are single-threaded), renders inside `renderer.Dispatcher.InvokeAsync`, reads `ToHtmlString()`, and disposes the renderer. The parameter set comes from `IPlotContextExtensions.Parameters` and names `RenderMode.Static` explicitly: `Plot.RenderMode` is `required`, but component activation does not enforce `required`, so an unnamed render mode silently exports as `Interactive` and spins up that handler's refresh machinery. `IPlotContextExtensionsTests` pins the set.

`SvgExtractor` turns that HTML into pure SVG. The renderer's output is **not** XML — `plot.razor.css` gives every `Plot.razor` element a bare `b-…` scoped-CSS attribute — so extraction parses it with **AngleSharp** (an inline `PackageReference` on `GGNet.Headless`) rather than a regex or `XDocument`. It selects the chart `svg` structurally, as the component root's own `svg` child; the loading indicator's `svg` is nested inside `div.spinner` and never matches. A component output with no chart `svg` throws `GGNetInternalException`.

Serialization is byte-defined, and the gallery goldens are pinned to exactly these rules:

- a child element is preceded by a newline and one tab per depth, **unless** the preceding sibling output was text;
- an element closes on its own line when its content begins with an element, and inline when it begins with text (`<text class="title">` versus `<text class="x-title">x <tspan…>`);
- an empty element in the set `line, circle, rect, path, stop` self-closes; every other empty element writes an open/close pair (`<defs></defs>`);
- `b-…` attributes and whitespace-only text nodes are dropped;
- a content text node is trimmed at its start when it is the first child and at its end when it is the last, and written verbatim otherwise;
- text and attribute values are escaped with `SecurityElement.Escape`, matching `Markdown.Text` — so mixed-content labels round-trip their `&apos;`/`&quot;`/`&amp;`/`&lt;` entities unchanged.

`SvgExtractorTests` pins every rule above; `GalleryTests.MarkdownTitle` pins the mixed-content shape end to end.

---

## 4. Goldens — Byte-Pinned SVG via Verify.XunitV3

Render-touching output is pinned byte-for-byte. Wiring in `tests/GGNet.Headless.Tests/`:

- **`VerifyConfig.cs`** (`[ModuleInitializer]`): a scrubber replaces nondeterministic plot ids `gg…` → `ggID` via a regex with a negative lookahead that preserves `--ggnet-*` variables. `Verifier.DerivePathInfo` routes `PublicApiTests` snapshots to `Api/` and everything else to `Gallery/`.
- **`GalleryTests`**: each fact arranges a plot, acts with `var svg = await plot.AsStringAsync();`, and asserts through `VerifySvg(svg)` — `XDocument.Parse(svg); await Verifier.Verify(svg, extension: "svg");`. `XDocument.Parse` additionally asserts the output is well-formed pure SVG (not an HTML fragment). One `[Fact]` per geom/scenario, one snapshot each — `Gallery/GalleryTests.<Name>.verified.svg` (~40 files).
- **`PublicApiTests`** pins the exported-type manifest: `assembly.GetExportedTypes()` ordered, verified as `.txt` (`Api/PublicApiTests.GGNet.verified.txt`, `…Headless.verified.txt`). This is the deliberate public-surface lock: widening it is an API decision, not a test fix.

**Re-pinning is a deliberate, eyeballed decision — never a reflex.** A failing `Verify` writes `*.received.*`; accept it into `*.verified.*` only after eyeballing the diff. CI surfaces received files via `actions/upload-artifact` on failure. If a change alters the SVG, expect gallery churn and confirm each diff is intended.

---

## 5. Culture Pinning

The invariance guarantee is tested, not assumed:

- **`LocaleTests`** — `GeometryIsCultureInvariantAcrossAllCultures` renders under invariant, then iterates **every** `CultureInfo.GetCultures(CultureTypes.AllCultures)`, asserting each normalized SVG equals the invariant output, matches no `\d,\d` (comma decimal), and contains no `−` (U+2212 minus). `LocalizedTicksAreAnExplicitOptIn` renders under `sv-SE` with a `formatter:` and asserts label *text* localizes while every *attribute* stays invariant — the crisp statement of the geometry/label boundary. `PolarGeometryIsCultureInvariant` covers `Coord_Polar`.
- **CI `test-culture` job** runs the whole suite under `LANG`/`LC_ALL = sv_SE.UTF-8` to keep the guarantee honest against a comma-decimal ambient culture.

When you add a formatter, a scale, or SVG-emitting code, add or extend the locale assertions — an invariance regression that only shows under an exotic culture is exactly what these tests exist to catch.
