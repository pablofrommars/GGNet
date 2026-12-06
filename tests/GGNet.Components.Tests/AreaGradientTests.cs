using System.Globalization;
using System.Text.RegularExpressions;

namespace GGNet.Components.Tests;

public class AreaGradientTests : BunitContext
{
	private sealed record P(double X, double Y);

	private static readonly P[] data = [new(0, -4), new(1, -1), new(2, 3), new(3, 5)];

	private static PlotContext<P, double, double> Context()
		=> PlotContext.Build(data, p => p.X, p => p.Y)
			.Geom_Area(fillOpacity: 0.5, baseline: AreaBaseline.PanelEdge, fillOpacityBottom: 0.0)
			.Style();

	private static double Number(AngleSharp.Dom.IElement element, string attribute)
		=> double.Parse(element.GetAttribute(attribute)!, CultureInfo.InvariantCulture);

	private static double[] Heights(AngleSharp.Dom.IElement path)
		=> [.. Regex.Matches(path.GetAttribute("d")!, @"[ML] \S+ (\S+)").Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))];

	private static void SpansThePanel(IRenderedComponent<Plot<P, double, double>> cut)
	{
		var panel = cut.Find("rect.panel");
		var gradient = cut.Find("linearGradient");

		gradient.GetAttribute("gradientUnits").Should().Be("userSpaceOnUse");
		Number(gradient, "y1").Should().Be(Number(panel, "y"));
		Number(gradient, "y2").Should().Be(Number(panel, "y") + Number(panel, "height"));
		cut.Find("path[fill^='url(']").GetAttribute("fill").Should().Be($"url(#{gradient.GetAttribute("id")})");
	}

	[Theory]
	[InlineData(RenderMode.InteractiveAuto)]
	[InlineData(RenderMode.Interactive)]
	public void ResizingThePlotResizesTheGradientAndKeepsTheFillOnTheLowerEdge(RenderMode mode)
	{
		// Arrange

		var cut = Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, Context())
			.Add(p => p.RenderMode, mode));
		cut.WaitForAssertion(() => cut.Find("linearGradient"));
		var before = Number(cut.Find("linearGradient"), "y2");

		// Act

		cut.Render(parameters => parameters.Add(p => p.Width, 390).Add(p => p.Height, 240));

		// Assert

		cut.WaitForAssertion(() =>
		{
			using var _ = new AssertionScope();
			var panel = cut.Find("rect.panel");
			var edge = Number(panel, "y") + Number(panel, "height");

			SpansThePanel(cut);
			Number(cut.Find("linearGradient"), "y2").Should().BeLessThan(before);
			Heights(cut.Find("path[fill^='url(']"))[data.Length..].Should().OnlyContain(y => Math.Abs(y - edge) < 1e-9);
		});
	}

	[Fact]
	public void APanPreviewCarriesTheGradientAndFindsFillBelowTheLowerEdge()
	{
		// Arrange

		JSInterop.Mode = JSRuntimeMode.Loose;

		// Act

		var cut = Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, Context())
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, new InteractivityOptions { Pan = true }));

		// Assert

		using var _ = new AssertionScope();
		var panel = cut.Find("rect.panel");
		var edge = Number(panel, "y") + Number(panel, "height");

		SpansThePanel(cut);
		cut.Find("[data-ggnet-pan] linearGradient").Should().NotBeNull();
		cut.Find("[data-ggnet-pan]").FirstElementChild!.HasAttribute("data-ggnet-marks-frame").Should().BeTrue();
		// One plot area below the edge, which is as far as the marks' clip reaches during a preview.
		Heights(cut.Find("path[fill^='url(']"))[data.Length..].Should().OnlyContain(y => Math.Abs(y - (edge + Number(panel, "height"))) < 1e-9);
	}

	[Fact]
	public void TwoMountedPlotsKeepTheirGradientsApart()
	{
		// Arrange

		var first = Context();
		var second = Context();

		// Act

		var one = Render<Plot<P, double, double>>(parameters => parameters.Add(p => p.Context, first).Add(p => p.RenderMode, RenderMode.InteractiveAuto));
		var other = Render<Plot<P, double, double>>(parameters => parameters.Add(p => p.Context, second).Add(p => p.RenderMode, RenderMode.InteractiveAuto));

		// Assert

		using var _ = new AssertionScope();
		var id = one.Find("linearGradient").GetAttribute("id")!;

		id.Should().StartWith(first.Id);
		other.Find("linearGradient").GetAttribute("id").Should().StartWith(second.Id).And.NotBe(id);
	}
}
