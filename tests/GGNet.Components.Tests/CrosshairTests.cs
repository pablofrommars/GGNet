using System.Globalization;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using NodaTime;

namespace GGNet.Components.Tests;

// The crosshair is drawn by the server from one x value held by the plot, in
// every panel sharing the x scale. The browser module moves it between frames;
// bUnit drives the two handlers that module calls.
public class CrosshairTests : BunitContext
{
	private const string ModulePath = "./_content/GGNet/Components/Panel.razor.js";

	public sealed record P(double X, double Y, string Group = "a");

	private enum Phase
	{
		Lag,
		Growth,
		Rest
	}

	private static readonly P[] data = [new(0, 2.0), new(10, 3.5), new(20, 2.8), new(40, 4.2)];

	private static readonly InteractivityOptions crosshair = new() { Crosshair = true };

	private readonly List<Inspection<double>?> positions = [];

	public CrosshairTests()
	{
		JSInterop.Mode = JSRuntimeMode.Loose;
	}

	private static PlotContext<P, double, double> PointPlot()
		=> PlotContext.Build(data, i => i.X, i => i.Y)
			.Geom_Point()
			.Style();

	private static PlotContext<P, double, double> Stacked()
		=> PlotContext.Build(data, i => i.X, i => i.Y)
			.Panel(panel => panel.Geom_Line().YLab("first"))
			.Panel(panel => panel.Geom_Point(y: i => i.Y * 1000).YLab("second, wider labels"))
			.Panel(panel => panel.Geom_Area())
			.Style();

	private IRenderedComponent<Plot<P, double, double>> Mount(PlotContext<P, double, double> context, InteractivityOptions? interactivity = null)
		=> Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, interactivity ?? crosshair)
			.Add(p => p.InspectionChanged, positions.Add));

	private static double Number(IElement element, string attribute)
		=> double.Parse(element.GetAttribute(attribute)!, CultureInfo.InvariantCulture);

	private static (double x, double width) Area<T, TX, TY>(IRenderedComponent<Panel<T, TX, TY>> panel)
		where TX : struct
		where TY : struct
	{
		var area = panel.Find("rect.panel");

		return (Number(area, "x"), Number(area, "width"));
	}

	private static double At<T, TX, TY>(IRenderedComponent<Panel<T, TX, TY>> panel, double fraction)
		where TX : struct
		where TY : struct
	{
		var (x, width) = Area(panel);

		return x + fraction * width;
	}

	private static double Fraction<T, TX, TY>(IRenderedComponent<Panel<T, TX, TY>> panel)
		where TX : struct
		where TY : struct
	{
		var (x, width) = Area(panel);

		return (Number(panel.Find("line.crosshair"), "x1") - x) / width;
	}

	private static bool Shown<TComponent>(IRenderedComponent<TComponent> panel)
		where TComponent : IComponent
		=> !panel.Find("[data-ggnet-cursor]").HasAttribute("visibility");

	[Fact]
	public void TheCursorIsEmittedOnlyWithTheCrosshairOptInAndStartsHidden()
	{
		// Arrange

		var plain = new InteractivityOptions();

		// Act

		var without = Mount(PointPlot(), plain);
		var with = Mount(PointPlot());

		// Assert

		using var _ = new AssertionScope();

		without.FindAll("[data-ggnet-cursor]").Should().BeEmpty();
		with.FindAll("[data-ggnet-cursor]").Should().ContainSingle().Which.GetAttribute("visibility").Should().Be("hidden");
		with.FindAll("rect[pointer-events=all]").Should().BeEmpty("the hover strips and their round trip per strip are gone");
	}

	[Fact]
	public void TheModuleIsToldTheCursorIsSharedAndContinuous()
	{
		// Arrange

		var module = JSInterop.SetupModule(ModulePath);
		module.SetupVoid("initialize", _ => true).SetVoidResult();

		// Act

		var cut = Mount(PointPlot());

		// Assert

		cut.WaitForAssertion(() => module.Invocations.Should().ContainSingle(i => i.Identifier == "initialize"));

		module.Invocations.Single(i => i.Identifier == "initialize").Arguments[^1]
			.Should().BeEquivalentTo(new { Cursor = "shared", CursorContinuous = true, Crosshair = true });
	}

	[Fact]
	public async Task AHoverPositionShowsAnUnpinnedLineWithItsLabel()
	{
		// Arrange

		var cut = Mount(PointPlot());
		var panel = cut.FindComponent<Panel<P, double, double>>();

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.5), false));

		// Assert

		using var _ = new AssertionScope();

		Shown(panel).Should().BeTrue();
		Fraction(panel).Should().BeApproximately(0.5, 1e-6);
		cut.Find("line.crosshair").ClassList.Should().NotContain("pinned");
		cut.Find("[data-ggnet-cursor]").HasAttribute("data-ggnet-pinned").Should().BeFalse();
		cut.Find("text.crosshair-label").TextContent.Trim().Should().MatchRegex("^[0-9]+(\\.[0-9]+)?$");
		positions.Should().ContainSingle().Which!.Pinned.Should().BeFalse();
	}

	[Fact]
	public async Task LeavingClearsAnUnpinnedLine()
	{
		// Arrange

		var cut = Mount(PointPlot());
		var panel = cut.FindComponent<Panel<P, double, double>>();
		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.5), false));

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorLeaveAsync());

		// Assert

		using var _ = new AssertionScope();

		Shown(panel).Should().BeFalse();
		positions.Should().HaveCount(2).And.HaveElementAt(1, null);
	}

	[Fact]
	public async Task LeavingKeepsAPinnedLine()
	{
		// Arrange

		var cut = Mount(PointPlot());
		var panel = cut.FindComponent<Panel<P, double, double>>();
		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.25), true));

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorLeaveAsync());

		// Assert

		using var _ = new AssertionScope();

		Shown(panel).Should().BeTrue();
		cut.Find("line.crosshair").ClassList.Should().Contain("pinned");
		cut.Find("[data-ggnet-cursor]").HasAttribute("data-ggnet-pinned").Should().BeTrue();
		positions.Should().ContainSingle().Which!.Pinned.Should().BeTrue();
	}

	[Fact]
	public async Task APositionOutsideThePlotAreaIsIgnored()
	{
		// Arrange

		var cut = Mount(PointPlot());
		var panel = cut.FindComponent<Panel<P, double, double>>();

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 1.2), true));

		// Assert

		using var _ = new AssertionScope();

		Shown(panel).Should().BeFalse();
		positions.Should().BeEmpty();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public async Task APositionInAnyPanelIsDrawnInEveryPanelAtTheSameValue(int origin)
	{
		// Arrange

		var cut = Mount(Stacked());
		var panels = cut.FindComponents<Panel<P, double, double>>();

		// Act

		await cut.InvokeAsync(() => panels[origin].Instance.OnCursorAsync(At(panels[origin], 0.3), true));

		// Assert

		using var _ = new AssertionScope();

		panels.Should().HaveCount(3).And.OnlyContain(panel => Shown(panel));
		panels.Select(Fraction).Should().OnlyContain(fraction => Math.Abs(fraction - 0.3) < 1e-6);
		cut.FindAll("line.crosshair").Should().HaveCount(3);
		positions.Should().ContainSingle();
	}

	[Fact]
	public void EachLineIsClippedToItsOwnPlotArea()
	{
		// Arrange

		var context = Stacked();

		// Act

		var cut = Mount(context);

		// Assert

		var clips = cut.FindAll("[data-ggnet-cursor]").Select(cursor => cursor.ParentElement!.GetAttribute("clip-path")).ToArray();

		using var _ = new AssertionScope();

		clips.Should().HaveCount(3).And.OnlyHaveUniqueItems();
		clips.Should().OnlyContain(clip => clip!.EndsWith("-area)", StringComparison.Ordinal));
	}

	[Fact]
	public void ASampleMarkerSitsAtTheSampleNotAtTheCursor()
	{
		// Arrange

		var context = PlotContext.Build(data, i => i.X, i => i.Y)
			.Geom_Line(inspect: new("Series", i => "v", InspectPolicy.Previous))
			.Style();
		var cut = Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, crosshair)
			.Add(p => p.Inspection, new Inspection<double>(17)));
		var between = (line: Number(cut.Find("line.crosshair"), "x1"), marker: Number(cut.Find("circle.crosshair-marker"), "cx"));

		// Act

		cut.Render(parameters => parameters.Add(p => p.Inspection, new Inspection<double>(10)));

		// Assert

		var onSample = Number(cut.Find("line.crosshair"), "x1");

		using var _ = new AssertionScope();

		between.marker.Should().BeApproximately(onSample, 1e-6);
		between.line.Should().BeGreaterThan(between.marker + 1);
		cut.FindAll("circle.crosshair-marker").Should().ContainSingle();
	}

	[Fact]
	public void AMissingReadingDrawsNoMarker()
	{
		// Arrange

		var context = PlotContext.Build(data, i => i.X, i => i.Y)
			.Geom_Line(inspect: new("Series", i => "v") { MaxDistance = 1 })
			.Style();

		// Act

		var cut = Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, crosshair)
			.Add(p => p.Inspection, new Inspection<double>(30)));

		// Assert

		using var _ = new AssertionScope();

		cut.FindAll("line.crosshair").Should().ContainSingle();
		cut.FindAll("circle.crosshair-marker").Should().BeEmpty();
	}

	[Fact]
	public async Task OnADiscreteAxisTheLineSnapsToTheCategoryUnderThePointer()
	{
		// Arrange

		(Phase Phase, double Value)[] rows = [(Phase.Lag, 1), (Phase.Growth, 2), (Phase.Rest, 3)];
		var context = PlotContext.Build(rows, row => row.Phase, row => row.Value).Geom_Bar().Style();
		var cut = Render<Plot<(Phase Phase, double Value), Phase, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, crosshair));
		var panel = cut.FindComponent<Panel<(Phase Phase, double Value), Phase, double>>();

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.45), false));
		var left = Fraction(panel);
		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.55), false));
		var right = Fraction(panel);

		// Assert

		using var _ = new AssertionScope();

		left.Should().BeApproximately(0.5, 0.02);
		right.Should().BeApproximately(left, 1e-9);
		cut.Find("text.crosshair-label").TextContent.Trim().Should().Be("Growth");
	}

	[Fact]
	public async Task WithFreeXFacetsTheLineStaysInItsPanelAndNeverPins()
	{
		// Arrange

		P[] faceted = [new(0, 1, "a"), new(10, 2, "a"), new(100, 3, "b"), new(200, 4, "b")];
		var context = PlotContext.Build(faceted, i => i.X, i => i.Y)
			.Geom_Point()
			.Facet_Wrap(i => i.Group, freeX: true)
			.Style();
		var module = JSInterop.SetupModule(ModulePath);
		module.SetupVoid("initialize", _ => true).SetVoidResult();
		var cut = Mount(context);
		var panels = cut.FindComponents<Panel<P, double, double>>();

		// Act

		await cut.InvokeAsync(() => panels[1].Instance.OnCursorAsync(At(panels[1], 0.5), true));
		var shown = panels.Select(panel => Shown(panel)).ToArray();
		var pinned = panels[1].Find("[data-ggnet-cursor]").HasAttribute("data-ggnet-pinned");
		await cut.InvokeAsync(() => panels[1].Instance.OnCursorLeaveAsync());

		// Assert

		using var _ = new AssertionScope();

		shown.Should().Equal(false, true);
		pinned.Should().BeFalse();
		Shown(panels[1]).Should().BeFalse();
		positions.Should().BeEmpty();
		module.Invocations.Where(i => i.Identifier == "initialize").Select(i => i.Arguments[^1])
			.Should().AllBeEquivalentTo(new { Cursor = "local", CursorContinuous = false });
	}

	[Fact]
	public async Task ASingleFreeXFacetIsStillLocalAndNeverPins()
	{
		// Arrange — one facet leaves one x scale, which must not make the plot share.

		P[] faceted = [new(0, 1, "a"), new(10, 2, "a")];
		var context = PlotContext.Build(faceted, i => i.X, i => i.Y)
			.Geom_Point()
			.Facet_Wrap(i => i.Group, freeX: true)
			.Style();
		var module = JSInterop.SetupModule(ModulePath);
		module.SetupVoid("initialize", _ => true).SetVoidResult();
		var cut = Mount(context);
		var panel = cut.FindComponent<Panel<P, double, double>>();

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.5), true));

		// Assert

		using var _ = new AssertionScope();

		Shown(panel).Should().BeTrue();
		panel.Find("[data-ggnet-cursor]").HasAttribute("data-ggnet-pinned").Should().BeFalse();
		positions.Should().BeEmpty();
		module.Invocations.Single(i => i.Identifier == "initialize").Arguments[^1]
			.Should().BeEquivalentTo(new { Cursor = "local", CursorContinuous = false });
	}
	[Theory]
	[InlineData(1, 0.0)]
	[InlineData(2, 0.5)]
	[InlineData(3, 1.0)]
	public async Task MeasuredLabelsClearTheLineAndLowerPanelsKeepTheirWholeLine(int count, double fraction)
	{
		// Arrange

		var context = PlotContext.Build(data, point => point.X, point => point.Y);
		for (var i = 0; i < count; i++)
		{
			context.Panel(panel => panel.Geom_Line());
		}
		context.Style(Style.Default(init: style =>
		{
			style.Cursor = new() { FirstPanelOnly = true, FontSize = 2, Gap = 5 };
			style.Panel.Spacing.Y = 0;
		}));
		var cut = Mount(context);
		var panels = cut.FindComponents<Panel<P, double, double>>();
		await cut.InvokeAsync(() => panels[0].Instance.OnCursorAsync(At(panels[0], fraction), true));
		var key = cut.Find("[data-ggnet-label-key]").GetAttribute("data-ggnet-label-key")!;

		// Act

		await cut.InvokeAsync(() => panels[0].Instance.OnCursorLabelMeasuredAsync(key, 160, 39));

		// Assert

		using var _ = new AssertionScope();
		var label = cut.FindAll("text.crosshair-label").Should().ContainSingle().Subject;
		Number(label, "font-size").Should().Be(32);
		Number(panels[0].Find("line.crosshair"), "y1").Should().Be(Number(label, "y") + 39 + 5);
		var (left, width) = Area(panels[0]);
		Number(label, "x").Should().BeInRange(left + 84, left + width - 84);
		Fraction(panels[0]).Should().BeApproximately(fraction, 0.00001);
		foreach (var lower in panels.Skip(1))
		{
			Number(lower.Find("line.crosshair"), "y1").Should().Be(Number(lower.Find("rect.panel"), "y"));
		}
	}

	[Fact]
	public async Task ResizedLabelFitsThePanelAndRejectsOldTextMeasurements()
	{
		// Arrange

		var context = PointPlot();
		context.Style!.Cursor = new() { FontSize = 3, Padding = 4, Gap = 4 };
		var cut = Mount(context);
		var panel = cut.FindComponent<Panel<P, double, double>>();
		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.5), true));
		var oldKey = cut.Find("[data-ggnet-label-key]").GetAttribute("data-ggnet-label-key")!;
		await cut.InvokeAsync(() => panel.Instance.OnCursorAsync(At(panel, 0.75), true));
		var key = cut.Find("[data-ggnet-label-key]").GetAttribute("data-ggnet-label-key")!;

		// Act

		await cut.InvokeAsync(() => panel.Instance.OnCursorLabelMeasuredAsync(key, 500, 60));
		await cut.InvokeAsync(() => panel.Instance.OnCursorLabelMeasuredAsync(oldKey, 1, 1));
		cut.Render(parameters => parameters.Add(plot => plot.Width, 240).Add(plot => plot.Height, 180));

		// Assert

		using var _ = new AssertionScope();
		var label = cut.Find("text.crosshair-label");
		var (left, width) = Area(panel);
		Number(label, "textLength").Should().BeApproximately(width - 8, 0.001);
		Number(label, "x").Should().BeApproximately(left + width / 2, 0.001);
		Number(panel.Find("line.crosshair"), "y1").Should().BeApproximately(Number(label, "y") + 64, 0.001);
		Fraction(panel).Should().BeApproximately(0.75, 0.00001);
	}

	public sealed record Timed(Instant At, double Value);

	private static readonly Instant noon = Instant.FromUtc(2026, 11, 5, 12, 0);

	private static readonly double lastMillisecond = Instant.MaxValue.ToUnixTimeMilliseconds();

	private readonly List<Inspection<Instant>?> instants = [];

	// A view wider than an Instant can hold is reached only by a gesture: SetXView takes Instant bounds.
	private async Task<IRenderedComponent<Plot<Timed, Instant, double>>> MountWidened(double min, double max, string timezone = "UTC", Inspection<Instant>? inspection = null)
	{
		Timed[] series = [.. Enumerable.Range(0, 10).Select(i => new Timed(noon + Duration.FromMinutes(30 * i), i))];
		var context = PlotContext.Build(series, t => t.At, t => t.Value)
			.Scale_X_Instant(timezone: timezone)
			.Geom_Line(inspect: new("Series", t => "v"))
			.Style();
		var cut = Render<Plot<Timed, Instant, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, new() { Crosshair = true, Pan = true })
			.Add(p => p.Inspection, inspection)
			.Add(p => p.InspectionChanged, instants.Add));
		var panel = cut.FindComponent<Panel<Timed, Instant, double>>().Instance;
		var (session, epoch) = TouchIdentity(cut);
		await cut.InvokeAsync(() => panel.OnTouchNavigateAsync(session, epoch, 1, min, max));
		instants.Clear();

		return cut;
	}

	// The cursor re-renders outside the call that moved it, so a throw while drawing it surfaces only here.
	private Exception? RenderFailure() => Renderer.UnhandledException.IsCompleted ? Renderer.UnhandledException.Result : null;

	private static (string session, long epoch) TouchIdentity(IRenderedComponent<Plot<Timed, Instant, double>> cut)
	{
		var stamp = cut.Find("[data-ggnet-view]").GetAttribute("data-ggnet-view")!.Split(' ');

		return (stamp[0], long.Parse(stamp[1], CultureInfo.InvariantCulture));
	}

	private static async Task InspectAsync(IRenderedComponent<Plot<Timed, Instant, double>> cut, string route, double fraction)
	{
		var panel = cut.FindComponent<Panel<Timed, Instant, double>>();
		var (min, max) = panel.Instance.XRange;
		var (session, epoch) = TouchIdentity(cut);

		await cut.InvokeAsync(() => route switch
		{
			"hover" => panel.Instance.OnCursorAsync(At(panel, fraction), false),
			"tap" => panel.Instance.OnCursorAsync(At(panel, fraction), true),
			"touch" => panel.Instance.OnTouchInspectAsync(session, epoch, 2, min + fraction * (max - min), false, false),
			_ => panel.Instance.OnTouchInspectAsync(session, epoch, 2, min + fraction * (max - min), true, false)
		});
	}

	[Theory]
	[InlineData("hover")]
	[InlineData("tap")]
	[InlineData("touch")]
	[InlineData("touch pinned")]
	public async Task InAViewWiderThanTheRangeAnUnrepresentablePositionSetsNoInspection(string route)
	{
		// Arrange

		var cut = await MountWidened(-1e19, 1e19);

		// Act

		await InspectAsync(cut, route, 0.05);

		// Assert

		using var _ = new AssertionScope();

		instants.Should().BeEmpty();
		cut.Instance.Readings.Should().BeNull();
		RenderFailure().Should().BeNull();
	}

	[Theory]
	[InlineData("hover")]
	[InlineData("tap")]
	[InlineData("touch")]
	[InlineData("touch pinned")]
	public async Task InAViewWiderThanTheRangeARepresentablePositionIsInspected(string route)
	{
		// Arrange — the middle of this view is the Unix epoch.

		var cut = await MountWidened(-1e19, 1e19);

		// Act

		await InspectAsync(cut, route, 0.5);

		// Assert

		using var _ = new AssertionScope();

		instants.Should().ContainSingle().Which!.X.Should().BeInRange(Instant.FromUnixTimeSeconds(0) - Duration.FromDays(1), Instant.FromUnixTimeSeconds(0) + Duration.FromDays(1));
		cut.Instance.Readings!.Inspection.Should().Be(instants[0]);
		cut.FindAll("text.crosshair-label").Should().ContainSingle().Which.TextContent.Trim().Should().NotBeEmpty();
		RenderFailure().Should().BeNull();
	}

	[Theory]
	[InlineData("ArrowRight")]
	[InlineData("ArrowLeft")]
	public async Task InAViewWiderThanTheRangeTheKeyboardStepFromAnUnrepresentableEdgeSetsNoInspection(string key)
	{
		// Arrange

		var cut = await MountWidened(-1e19, 1e19);

		// Act

		await cut.Find("div.ggnet").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = key });

		// Assert

		using var _ = new AssertionScope();

		instants.Should().BeEmpty();
		RenderFailure().Should().BeNull();
	}

	[Fact]
	public async Task InAViewWiderThanTheRangeTheKeyboardStepsFromAnInspectedSample()
	{
		// Arrange

		var cut = await MountWidened(-1e19, 1e19, inspection: new(noon + Duration.FromMinutes(30)));

		// Act

		await cut.Find("div.ggnet").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

		// Assert

		using var _ = new AssertionScope();

		instants.Should().ContainSingle().Which.Should().Be(new Inspection<Instant>(noon + Duration.FromMinutes(60)));
		RenderFailure().Should().BeNull();
	}

	[Theory]
	[InlineData("hover")]
	[InlineData("touch")]
	public async Task APositionTooCloseToTheEdgeToHaveALocalTimeInTheZoneIsStillInspected(string route)
	{
		// Arrange — Stockholm runs an hour ahead of UTC, so its clock cannot show the last hour an Instant can hold.

		var cut = await MountWidened(lastMillisecond - 40 * 60_000.0, lastMillisecond + 20 * 60_000.0, "Europe/Stockholm");

		// Act

		await InspectAsync(cut, route, 0.5);

		// Assert

		var middle = Instant.MaxValue - Duration.FromMinutes(10);

		using var _ = new AssertionScope();

		instants.Should().ContainSingle().Which!.X.Should().BeInRange(middle - Duration.FromSeconds(1), middle + Duration.FromSeconds(1));
		cut.Instance.Readings!.Values.Should().ContainSingle();
		RenderFailure().Should().BeNull();
		cut.FindAll("line.crosshair").Should().ContainSingle();
	}

	[Fact]
	public async Task AHostInspectionAtTheLastInstantIsRead()
	{
		// Arrange

		// Act

		var cut = await MountWidened(-1e19, 1e19, inspection: new(Instant.MaxValue));

		// Assert

		using var _ = new AssertionScope();

		cut.Instance.Readings!.Inspection.Should().Be(new Inspection<Instant>(Instant.MaxValue));
		cut.Instance.Readings.Values.Should().ContainSingle();
		RenderFailure().Should().BeNull();
	}
}
