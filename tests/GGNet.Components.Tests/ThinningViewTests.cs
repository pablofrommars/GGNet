using System.Globalization;
using System.Text.RegularExpressions;

namespace GGNet.Components.Tests;

public class ThinningViewTests : BunitContext
{
	private sealed record P(double X, double Y);

	// The default stroke width of Geom_Line: the drawn extent is widened by it.
	private const double Stroke = 1.07;

	private static readonly P[] month = [.. Enumerable.Range(0, 43_200).Select(i => new P(i, Math.Sin(i / 900.0) + 0.2 * Math.Sin(i / 7.0)))];

	private static PlotContext<P, double, double> Zoomed()
	{
		var context = PlotContext.Build(month, p => p.X, p => p.Y)
			.Geom_Line()
			.Style();

		context.SetXView(20_000, 21_000);

		return context;
	}

	private (double left, double width, List<double> drawn) Draw(RenderMode mode, InteractivityOptions? interactivity)
	{
		JSInterop.Mode = JSRuntimeMode.Loose;

		var cut = Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, Zoomed())
			.Add(p => p.RenderMode, mode)
			.Add(p => p.Interactivity, interactivity));

		cut.WaitForAssertion(() => cut.FindAll("path").Should().NotBeEmpty());

		var bounds = cut.Find("clipPath[id$='-area'] rect");
		var d = cut.FindAll("path").Select(path => path.GetAttribute("d")!).MaxBy(value => value.Length)!;

		return (
			double.Parse(bounds.GetAttribute("x")!, CultureInfo.InvariantCulture),
			double.Parse(bounds.GetAttribute("width")!, CultureInfo.InvariantCulture),
			[.. Regex.Matches(d, @"[ML] (\S+) \S+").Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))]);
	}

	[Theory]
	[InlineData(RenderMode.Interactive)]
	[InlineData(RenderMode.InteractiveAuto)]
	public void WithPanTheLineIsDrawnOneWindowWidthBeyondEachEdgeAndNoFurther(RenderMode mode)
	{
		// Arrange

		// Act

		var (left, width, drawn) = Draw(mode, new InteractivityOptions { Pan = true });

		// Assert — one neighbour beyond the margin on each side, so the line runs off its edge.

		using var _ = new AssertionScope();

		drawn.Count(px => px < left - width - Stroke).Should().Be(1);
		drawn.Count(px => px > left + 2 * width + Stroke).Should().Be(1);
		drawn.Count(px => px < left).Should().BeGreaterThan(100);
		drawn.Count(px => px > left + width).Should().BeGreaterThan(100);
	}

	[Theory]
	[InlineData(RenderMode.Interactive)]
	[InlineData(RenderMode.InteractiveAuto)]
	[InlineData(RenderMode.Static)]
	public void WithoutInteractivityTheLineStopsOnePointBeyondTheWindow(RenderMode mode)
	{
		// Arrange

		// Act

		var (left, width, drawn) = Draw(mode, null);

		// Assert

		using var _ = new AssertionScope();

		drawn.Count(px => px < left - Stroke).Should().Be(1);
		drawn.Count(px => px > left + width + Stroke).Should().Be(1);
		drawn.Should().HaveCountGreaterThan(500);
	}
}
