using GGNet.Geoms.Area;

namespace GGNet.Headless.Tests;

public class AreaBaselineTests
{
	public sealed record Row(double X, double Y);

	private static readonly XNamespace ns = "http://www.w3.org/2000/svg";

	// Crosses zero, as a temperature around freezing does.
	private static readonly Row[] crossing = [new(0, -4), new(1, -1), new(2, 3), new(3, 5)];

	// A gravity curve: far from zero, in a narrow band.
	private static readonly Row[] gravity = [new(0, 1.050), new(1, 1.032), new(2, 1.018), new(3, 1.010)];

	private static PlotContext<Row, double, double> Plot(Row[] rows) => PlotContext.Build(rows, row => row.X, row => row.Y);

	private static PlotContext<Row, double, double> Panel(Row[] rows, Action<PanelFactory<Row, double, double>> layer)
		=> Plot(rows).Panel(panel =>
		{
			layer(panel);

			return panel;
		});

	private static double Number(XElement element, string attribute)
		=> double.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);

	private static double LowerEdge(XDocument document)
	{
		var panel = document.Descendants(ns + "rect").Single(rect => rect.Attribute("class")?.Value == "panel");

		return Number(panel, "y") + Number(panel, "height");
	}

	private static (double x, double y)[] Vertices(XDocument document)
	{
		var fill = document.Descendants(ns + "path").Single(path => path.Attribute("fill")?.Value != "none");

		return [.. Regex.Matches(fill.Attribute("d")!.Value, @"[ML] (\S+) (\S+)")
			.Select(match => (
				double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
				double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)))];
	}

	private static string Normalize(string svg) => Regex.Replace(svg, "gg(?!net-)[A-Za-z0-9_-]+", "ggID");

	[Fact]
	public async Task ZeroStaysTheDefaultAcrossASignChange()
	{
		// Arrange

		var implicitZero = Plot(crossing).Geom_Area();
		var explicitZero = Plot(crossing).Geom_Area(baseline: AreaBaseline.Zero);

		// Act

		var svg = await implicitZero.Style().AsStringAsync();
		var same = await explicitZero.Style().AsStringAsync();
		var area = (Shapes.Area)implicitZero.Panels[0].Geoms[0].Layer[0].Value!;

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var zero = Vertices(document)[^1].y;

		Normalize(same).Should().Be(Normalize(svg));
		Enumerable.Range(0, area.Points.Count).Select(i => area.Points[i].ymin).Should().OnlyContain(ymin => ymin == 0.0);
		Vertices(document)[crossing.Length..].Should().OnlyContain(vertex => vertex.y == zero);
		zero.Should().BeLessThan(LowerEdge(document));
		Vertices(document)[0].y.Should().BeGreaterThan(zero, "the fill flips to above the curve below zero");
	}

	[Fact]
	public async Task PanelEdgeFillsDownToTheLowerEdgeAcrossASignChange()
	{
		// Arrange

		var context = Plot(crossing).Geom_Area(baseline: AreaBaseline.PanelEdge);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var edge = LowerEdge(document);
		var vertices = Vertices(document);

		vertices.Should().HaveCount(2 * crossing.Length);
		vertices[crossing.Length..].Should().OnlyContain(vertex => Math.Abs(vertex.y - edge) < 1e-9);
		vertices[..crossing.Length].Should().OnlyContain(vertex => vertex.y < edge);
		vertices[..crossing.Length].Select(vertex => vertex.y).Should().BeInDescendingOrder("the curve rises through zero without the fill changing side");
	}

	[Fact]
	public async Task PanelEdgeTrainsYByTheDataOnly()
	{
		// Arrange

		var zero = Plot(gravity).Geom_Area();
		var edge = Plot(gravity).Geom_Area(baseline: AreaBaseline.PanelEdge);

		// Act

		await zero.Style().AsStringAsync();
		await edge.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		zero.Positions.Y.Scales[0].Range.min.Should().BeLessThanOrEqualTo(0.0);
		edge.Positions.Y.Scales[0].Range.min.Should().BeInRange(1.0, 1.010);
		edge.Positions.Y.Scales[0].Range.max.Should().BeInRange(1.050, 1.060);
	}

	[Theory]
	[InlineData(-2.0, 2.0)]
	[InlineData(-100.0, -3.0)]
	[InlineData(4.0, 50.0)]
	public async Task PanelEdgeHoldsUnderAnyYWindow(double min, double max)
	{
		// Arrange

		var context = Plot(crossing).Geom_Area(baseline: AreaBaseline.PanelEdge);
		context.SetYView(min, max);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		var document = XDocument.Parse(svg);
		var edge = LowerEdge(document);

		Vertices(document)[crossing.Length..].Should().OnlyContain(vertex => Math.Abs(vertex.y - edge) < 1e-9);
	}

	[Theory]
	[InlineData(-10.0)]
	[InlineData(2.0)]
	public async Task AFixedBaselineFillsFromItsValueAndTrainsYToIt(double value)
	{
		// Arrange

		var context = Plot(crossing).Geom_Area(baseline: AreaBaseline.At(value));

		// Act

		await context.Style().AsStringAsync();
		var area = (Shapes.Area)context.Panels[0].Geoms[0].Layer[0].Value!;
		var (min, max) = context.Positions.Y.Scales[0].Range;

		// Assert

		using var _ = new AssertionScope();
		Enumerable.Range(0, area.Points.Count).Select(i => area.Points[i].ymin).Should().OnlyContain(ymin => ymin == value);
		min.Should().BeLessThanOrEqualTo(Math.Min(value, -4.0));
		max.Should().BeGreaterThanOrEqualTo(5.0);
	}

	[Fact]
	public async Task AFixedBaselineIsReadInDataUnitsOnATransformedAxis()
	{
		// Arrange

		Row[] rows = [new(0, 100), new(1, 1000)];
		var context = Plot(rows).Scale_Y_Log10().Geom_Area(baseline: AreaBaseline.At(10.0));

		// Act

		await context.Style().AsStringAsync();
		var area = (Shapes.Area)context.Panels[0].Geoms[0].Layer[0].Value!;

		// Assert

		area.Points[0].ymin.Should().Be(1.0);
	}

	public static TheoryData<string, Func<AreaBaseline, double?, PlotContext<Row, double, double>>> Overloads => new()
	{
		{ "context", (baseline, bottom) => Plot(crossing).Geom_Area(baseline: baseline, fillOpacityBottom: bottom) },
		{ "context source", (baseline, bottom) => Plot(crossing).Geom_Area(crossing, row => row.X, row => row.Y, baseline: baseline, fillOpacityBottom: bottom) },
		{ "panel", (baseline, bottom) => Panel(crossing, panel => panel.Geom_Area(baseline: baseline, fillOpacityBottom: bottom)) },
		{ "panel source", (baseline, bottom) => Panel(crossing, panel => panel.Geom_Area(crossing, row => row.X, row => row.Y, baseline: baseline, fillOpacityBottom: bottom)) }
	};

	[Theory]
	[MemberData(nameof(Overloads))]
	public async Task EveryOverloadHandsBothOptionsToTheGeom(string overload, Func<AreaBaseline, double?, PlotContext<Row, double, double>> build)
	{
		// Arrange

		var context = build(AreaBaseline.At(-7.0), 0.25);

		// Act

		await context.Style().AsStringAsync();
		var geom = (Area<Row, double, double>)context.Panels[0].Geoms[0];

		// Assert

		using var _ = new AssertionScope(overload);
		geom.Baseline.Should().Be(AreaBaseline.At(-7.0));
		geom.FillOpacityBottom.Should().Be(0.25);
	}

	[Fact]
	public void EveryOverloadDefaultsToZeroAndAUniformFill()
	{
		// Arrange

		var overloads = typeof(BuilderExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static)
			.Where(method => method.Name == nameof(BuilderExtensions.Geom_Area))
			.ToArray();

		// Act

		var baselines = overloads.Select(method => method.GetParameters().Single(parameter => parameter.Name == "baseline")).ToArray();
		var bottoms = overloads.Select(method => method.GetParameters().Single(parameter => parameter.Name == "fillOpacityBottom")).ToArray();

		// Assert

		using var _ = new AssertionScope();
		overloads.Should().HaveCount(Overloads.Count);
		baselines.Should().OnlyContain(parameter => parameter.ParameterType == typeof(AreaBaseline) && parameter.HasDefaultValue && parameter.DefaultValue == null);
		bottoms.Should().OnlyContain(parameter => parameter.ParameterType == typeof(double?) && parameter.HasDefaultValue && parameter.DefaultValue == null);
		default(AreaBaseline).Should().Be(AreaBaseline.Zero);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void AStackKeepsItsZeroBaseline(bool edge)
	{
		// Arrange

		var baseline = edge ? AreaBaseline.PanelEdge : AreaBaseline.At(1.0);

		// Act

		Action act = () => Plot(crossing).Geom_Area(position: PositionAdjustment.Stack, baseline: baseline);

		// Assert

		act.Should().Throw<GGNetUserException>().WithMessage("*baseline*Identity*");
	}

	[Fact]
	public void AFixedBaselineNeedsANumericYAxis()
	{
		// Arrange

		(double X, DayOfWeek Day)[] rows = [(0, DayOfWeek.Monday), (1, DayOfWeek.Tuesday)];
		var context = PlotContext.Build(rows, row => row.X, row => row.Day);

		// Act

		Action act = () => context.Geom_Area(baseline: AreaBaseline.At(1.0));

		// Assert

		act.Should().Throw<GGNetUserException>().WithMessage("*AreaBaseline.At*numeric*");
	}

	[Theory]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void AFixedBaselineIsFinite(double value)
	{
		// Arrange

		// Act

		Action act = () => AreaBaseline.At(value);

		// Assert

		act.Should().Throw<GGNetUserException>().WithMessage("*finite*");
	}
}
