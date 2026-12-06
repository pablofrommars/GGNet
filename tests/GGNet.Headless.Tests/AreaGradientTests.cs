namespace GGNet.Headless.Tests;

public class AreaGradientTests
{
	public sealed record Row(double X, double Y, string Series);

	private static readonly XNamespace ns = "http://www.w3.org/2000/svg";

	private static readonly Row[] rows = [new(0, -4, "a"), new(1, -1, "a"), new(2, 3, "a"), new(3, 5, "a")];

	private static PlotContext<Row, double, double> Plot() => PlotContext.Build(rows, row => row.X, row => row.Y);

	private static double Number(XElement element, string attribute)
		=> double.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);

	private static XElement[] Panels(XDocument document)
		=> [.. document.Descendants(ns + "rect").Where(rect => rect.Attribute("class")?.Value == "panel")];

	private static XElement[] Gradients(XDocument document)
		=> [.. document.Descendants(ns + "linearGradient")];

	private static XElement[] Fills(XDocument document)
		=> [.. document.Descendants(ns + "path").Where(path => path.Attribute("fill")?.Value != "none")];

	private static void SpansItsPanel(XElement gradient, XElement panel)
	{
		gradient.Attribute("gradientUnits")!.Value.Should().Be("userSpaceOnUse");
		Number(gradient, "x1").Should().Be(Number(gradient, "x2"));
		Number(gradient, "y1").Should().Be(Number(panel, "y"));
		Number(gradient, "y2").Should().Be(Number(panel, "y") + Number(panel, "height"));
	}

	[Fact]
	public async Task TheFillFadesFromTheTopOfThePanelToItsBottomInOneColor()
	{
		// Arrange

		var context = Plot().Geom_Area(fill: "var(--series)", fillOpacity: 0.6, fillOpacityBottom: 0.05);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var gradient = Gradients(document).Should().ContainSingle().Subject;
		var fill = Fills(document).Should().ContainSingle().Subject;
		var stops = gradient.Elements(ns + "stop").ToArray();

		SpansItsPanel(gradient, Panels(document).Single());
		stops.Select(stop => stop.Attribute("offset")!.Value).Should().Equal("0", "1");
		stops.Select(stop => stop.Attribute("stop-color")!.Value).Should().Equal("var(--series)", "var(--series)");
		stops.Select(stop => stop.Attribute("stop-opacity")!.Value).Should().Equal("0.6", "0.05");
		fill.Attribute("fill")!.Value.Should().Be($"url(#{gradient.Attribute("id")!.Value})");
		fill.Attribute("fill-opacity").Should().BeNull();
		gradient.Ancestors(ns + "svg").Should().ContainSingle("the gradient is part of the plot's own SVG");
	}

	[Fact]
	public async Task AUniformFillEmitsNoGradient()
	{
		// Arrange

		var context = Plot().Geom_Area(fill: "red", fillOpacity: 0.6);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var fill = Fills(document).Should().ContainSingle().Subject;

		Gradients(document).Should().BeEmpty();
		fill.Attribute("fill")!.Value.Should().Be("red");
		fill.Attribute("fill-opacity")!.Value.Should().Be("0.6");
	}

	[Theory]
	[InlineData(448.0, 269.0, 171.0)]
	[InlineData(3.0, 1.0, 0.0)]
	public async Task EachPanelSizesItsOwnGradient(double first, double second, double third)
	{
		// Arrange — sub-panels of unequal heights, three or two of them, as a host stacks its charts.

		var heights = new[] { first, second, third }.Where(height => height > 0.0).ToArray();
		var context = Plot();

		foreach (var height in heights)
		{
			context.Panel(panel => panel.Geom_Area(fillOpacity: 0.5, fillOpacityBottom: 0.0), height: height);
		}

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var panels = Panels(document);
		var gradients = Gradients(document);
		var fills = Fills(document);

		panels.Should().HaveCount(heights.Length);
		gradients.Should().HaveCount(heights.Length);
		gradients.Select(gradient => gradient.Attribute("id")!.Value).Should().OnlyHaveUniqueItems();
		panels.Select(panel => Number(panel, "height")).Should().OnlyHaveUniqueItems().And.BeInDescendingOrder();

		for (var i = 0; i < panels.Length; i++)
		{
			SpansItsPanel(gradients[i], panels[i]);
			fills[i].Attribute("fill")!.Value.Should().Be($"url(#{gradients[i].Attribute("id")!.Value})");
		}
	}

	[Theory]
	[InlineData(720.0, 576.0)]
	[InlineData(390.0, 240.0)]
	[InlineData(1600.0, 900.0)]
	public async Task TheGradientFollowsThePlotSize(double width, double height)
	{
		// Arrange

		var context = Plot().Geom_Area(fillOpacity: 0.5, fillOpacityBottom: 0.0);

		// Act

		var svg = await context.Style().AsStringAsync(width, height);

		// Assert

		var document = XDocument.Parse(svg);

		SpansItsPanel(Gradients(document).Single(), Panels(document).Single());
	}

	[Fact]
	public async Task TheGradientKeepsThePanelExtentUnderAViewWindow()
	{
		// Arrange

		var whole = Plot().Geom_Area(baseline: AreaBaseline.PanelEdge, fillOpacity: 0.5, fillOpacityBottom: 0.0);
		var windowed = Plot().Geom_Area(baseline: AreaBaseline.PanelEdge, fillOpacity: 0.5, fillOpacityBottom: 0.0);
		windowed.SetXView(0.5, 2.5);
		windowed.SetYView(-2.0, 1.0);

		// Act

		var before = XDocument.Parse(await whole.Style().AsStringAsync());
		var after = XDocument.Parse(await windowed.Style().AsStringAsync());

		// Assert

		using var _ = new AssertionScope();
		SpansItsPanel(Gradients(after).Single(), Panels(after).Single());
		Number(Gradients(after).Single(), "y1").Should().Be(Number(Gradients(before).Single(), "y1"));
		Number(Gradients(after).Single(), "y2").Should().Be(Number(Gradients(before).Single(), "y2"));
		Fills(after).Single().Attribute("d")!.Value.Should().NotBe(Fills(before).Single().Attribute("d")!.Value);
	}

	[Fact]
	public async Task EachSeriesFadesInItsOwnColor()
	{
		// Arrange

		Row[] series = [.. rows, new(0, 2, "b"), new(1, 2, "b"), new(2, 2, "b"), new(3, 2, "b")];
		var context = PlotContext.Build(series, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["red", "blue"], guide: false)
			.Geom_Area(fillOpacity: 0.5, fillOpacityBottom: 0.1);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		using var _ = new AssertionScope();
		var document = XDocument.Parse(svg);
		var gradients = Gradients(document);

		gradients.Should().HaveCount(2);
		gradients.Select(gradient => gradient.Attribute("id")!.Value).Should().OnlyHaveUniqueItems();
		gradients.Select(gradient => gradient.Elements(ns + "stop").Select(stop => stop.Attribute("stop-color")!.Value).Distinct().Single())
			.Should().BeEquivalentTo("red", "blue");
		Fills(document).Select(fill => fill.Attribute("fill")!.Value)
			.Should().Equal(gradients.Select(gradient => $"url(#{gradient.Attribute("id")!.Value})"));
	}

	[Fact]
	public async Task TwoPlotsOfTheSameChartDoNotShareAGradientId()
	{
		// Arrange

		var first = Plot().Geom_Area(fillOpacity: 0.5, fillOpacityBottom: 0.0);
		var second = Plot().Geom_Area(fillOpacity: 0.5, fillOpacityBottom: 0.0);

		// Act

		var one = XDocument.Parse(await first.Style().AsStringAsync());
		var other = XDocument.Parse(await second.Style().AsStringAsync());

		// Assert

		using var _ = new AssertionScope();
		var id = Gradients(one).Single().Attribute("id")!.Value;

		id.Should().StartWith(first.Id);
		Gradients(other).Single().Attribute("id")!.Value.Should().StartWith(second.Id).And.NotBe(id);
	}

	[Fact]
	public async Task AStackedAreaFadesToo()
	{
		// Arrange

		Row[] series = [.. rows.Select(row => row with { Y = Math.Abs(row.Y) }), new(0, 2, "b"), new(1, 2, "b"), new(2, 2, "b"), new(3, 2, "b")];
		var context = PlotContext.Build(series, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["red", "blue"], guide: false)
			.Geom_Area(position: PositionAdjustment.Stack, fillOpacityBottom: 0.2);

		// Act

		var svg = await context.Style().AsStringAsync();

		// Assert

		var document = XDocument.Parse(svg);

		Gradients(document).Should().HaveCount(2).And.AllSatisfy(gradient => SpansItsPanel(gradient, Panels(document).Single()));
	}
}
