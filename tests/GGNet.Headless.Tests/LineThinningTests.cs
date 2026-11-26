using GGNet.Components;
using GGNet.Geoms;
using GGNet.Scene;
using GGNet.Shapes;
using GGNet.Transformations;

namespace GGNet.Headless.Tests;

public class LineThinningTests
{
	// One data unit is one pixel along x, and y runs downward on screen.
	private sealed class PixelCoord : ICoord
	{
		public double ToX(double value) => value;

		public (double min, double max) XRange => (0, 100);

		public ITransformation<double> XTransformation => Identity<double>.Instance;

		public double ToY(double value) => 100.0 - value;

		public (double min, double max) YRange => (0, 100);

		public ITransformation<double> YTransformation => Identity<double>.Instance;

		public (double x, double y) Unproject(double px, double py) => (px, 100.0 - py);
	}

	private sealed class FakeGeom(bool thinned = true) : IGeom
	{
		public List<Shape> Layer { get; } = [];

		public bool Thinned => thinned;

		public void Train()
		{
		}

		public void Legend()
		{
		}

		public void Shape()
		{
		}

		public void Clear() => Layer.Clear();
	}

	private static readonly Zone zone = new() { X = 0, Y = 0, Width = 100, Height = 100 };

	private static string Stroke(IEnumerable<(double x, double y)> points, double margin = 0.0, double strokeWidth = 0.0, bool thinned = true, bool cartesian = true)
	{
		var path = new Shapes.Path { Aesthetic = new() { StrokeWidth = strokeWidth } };

		foreach (var point in points)
		{
			path.Points.Add(point);
		}

		var geom = new FakeGeom(thinned);
		geom.Layer.Add(path);

		var scene = ShapeComposer.Compose([geom], new PixelCoord(), zone, margin, cartesian);

		return scene[0] switch { ScreenStroke stroke => stroke.D, var other => throw new InvalidOperationException($"expected stroke, got {other}") };
	}

	private static List<List<(double x, double y)>> Subpaths(string d)
	{
		var subpaths = new List<List<(double x, double y)>>();

		foreach (Match match in Regex.Matches(d, @"([ML]) (\S+) (\S+)"))
		{
			if (match.Groups[1].Value == "M")
			{
				subpaths.Add([]);
			}

			subpaths[^1].Add((double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)));
		}

		return subpaths;
	}

	// Sixteenths of a pixel are exact in binary, so expected coordinates can be written down.
	private static (double x, double y) At(int sixteenths, double y) => (sixteenths / 16.0, y);

	[Fact]
	public void ACrowdedPixelColumnKeepsItsFirstLowestHighestAndLastPoint()
	{
		// Arrange

		(double x, double y)[] points =
		[
			At(0, 50), At(1, 10), At(2, 70), At(3, 30), At(4, 90), At(5, 20), At(6, 80), At(7, 40), At(8, 60), At(9, 55),
			At(80, 50)
		];

		// Act

		var d = Stroke(points);

		// Assert

		d.Should().Be(" M 0 50 L 0.0625 90 L 0.25 10 L 0.5625 45 L 5 50");
	}

	[Fact]
	public void TheExtremesKeepTheOrderTheyHadInTheData()
	{
		// Arrange

		(double x, double y)[] points = [At(0, 50), At(1, 90), At(2, 60), At(3, 10), At(4, 40), At(5, 55)];

		// Act

		var d = Stroke(points);

		// Assert

		d.Should().Be(" M 0 50 L 0.0625 10 L 0.1875 90 L 0.3125 45");
	}

	[Fact]
	public void AColumnOfFourPointsOrFewerIsDrawnAsItIs()
	{
		// Arrange

		(double x, double y)[] points = [At(0, 50), At(1, 52), At(2, 54), At(3, 56), At(16, 1), At(17, 2), At(40, 3)];

		// Act

		var d = Stroke(points);

		// Assert

		d.Should().Be(" M 0 50 L 0.0625 48 L 0.125 46 L 0.1875 44 L 1 99 L 1.0625 98 L 2.5 97");
	}

	[Fact]
	public void APenLiftInsideACrowdedColumnStillSplitsThePath()
	{
		// Arrange

		(double x, double y)[] points =
		[
			At(0, 50), At(1, 10), At(2, 70), At(3, 30), At(4, 90), At(5, 20),
			At(6, double.NaN),
			At(7, 40), At(8, 60), At(9, 55), At(10, 5), At(11, 95), At(12, 50)
		];

		// Act

		var subpaths = Subpaths(Stroke(points));

		// Assert

		subpaths.Should().HaveCount(2);
		subpaths[0].Should().Equal((0, 50), (0.0625, 90), (0.25, 10), (0.3125, 80));
		subpaths[1].Should().Equal((0.4375, 60), (0.625, 95), (0.6875, 5), (0.75, 50));
	}

	[Fact]
	public void ThirtyDaysAcrossAHundredPixelsKeepEveryColumnsRangeWithinFourVerticesEach()
	{
		// Arrange

		var points = Enumerable.Range(0, LongSeries.ThirtyDays)
			.Select(i => (x: i * 100.0 / LongSeries.ThirtyDays, y: 50.0 + 30.0 * Math.Sin(i / 900.0) + 15.0 * Math.Sin(i / 7.0)))
			.ToList();

		var expected = points
			.GroupBy(point => Math.Floor(point.x))
			.ToDictionary(column => column.Key, column => (top: column.Min(point => 100.0 - point.y), bottom: column.Max(point => 100.0 - point.y)));

		// Act

		var drawn = Subpaths(Stroke(points)).Should().ContainSingle().Subject;

		// Assert

		using var _ = new AssertionScope();

		drawn.Should().HaveCountLessThanOrEqualTo(4 * 100 + 4);
		drawn[0].Should().Be((points[0].x, 100.0 - points[0].y));
		drawn[^1].Should().Be((points[^1].x, 100.0 - points[^1].y));
		drawn.GroupBy(point => Math.Floor(point.x))
			.ToDictionary(column => column.Key, column => (top: column.Min(point => point.y), bottom: column.Max(point => point.y)))
			.Should().Equal(expected);
	}

	private static double PlotAreaWidth(string svg)
		=> double.Parse(Regex.Match(svg, "-area\">\\s*<rect x=\"[^\"]*\" y=\"[^\"]*\" width=\"([^\"]*)\"").Groups[1].Value, CultureInfo.InvariantCulture);

	[Fact]
	public async Task ThirtyDaysOfALineDrawWithinFourVerticesPerPixelColumnOfThePlotArea()
	{
		// Arrange

		var plot = LongSeries.GravityDetail(LongSeries.Generate(LongSeries.ThirtyDays));

		// Act

		var svg = await plot.AsStringAsync(width: 700);

		// Assert

		LongSeries.LongestPath(svg).Should().BeInRange(100, (int)(4 * PlotAreaWidth(svg)) + 4);
	}

	[Fact]
	public async Task ThirtyDaysOfATargetLineKeepEveryPenLift()
	{
		// Arrange — the target changes every five days and lifts the pen at each change.

		var plot = LongSeries.TemperatureDetail(LongSeries.Generate(LongSeries.ThirtyDays), relays: false);

		// Act

		var svg = await plot.AsStringAsync(width: 700);

		// Assert

		Regex.Matches(svg, " d=\"([^\"]*)\"").Sum(match => match.Groups[1].Value.Count(c => c == 'M')).Should().Be(1 + 6);
	}

	private static string Outline(IEnumerable<(double x, double ymin, double ymax)> points)
	{
		var area = new Shapes.Area { Aesthetic = new() };

		foreach (var point in points)
		{
			area.Points.Add(point);
		}

		var geom = new FakeGeom();
		geom.Layer.Add(area);

		var scene = ShapeComposer.Compose([geom], new PixelCoord(), zone);

		return scene[0] switch { ScreenFill fill => fill.D, var other => throw new InvalidOperationException($"expected fill, got {other}") };
	}

	[Fact]
	public void ACrowdedColumnOfAnAreaKeepsTheExtremesOfBothEdges()
	{
		// Arrange

		(double x, double ymin, double ymax)[] points =
		[
			(0 / 16.0, 10, 50), (1 / 16.0, 5, 90), (2 / 16.0, 20, 60), (3 / 16.0, 2, 30), (4 / 16.0, 15, 70), (5 / 16.0, 10, 55),
			(5.0, 10, 50)
		];

		// Act

		var d = Outline(points);

		// Assert — forward along the upper edge, then backward along the lower one.

		d.Should().Be("M 0 50 L 0.0625 10 L 0.1875 70 L 0.3125 45 L 5 50 L 5 90 L 0.3125 90 L 0.1875 98 L 0.125 80 L 0 90 Z");
	}

	[Fact]
	public void ThirtyDaysOfAnAreaAcrossAHundredPixelsKeepEveryColumnsEnvelopeWithinEightVerticesEach()
	{
		// Arrange

		var points = Enumerable.Range(0, LongSeries.ThirtyDays)
			.Select(i => (x: i * 100.0 / LongSeries.ThirtyDays, ymin: 20.0 + 10.0 * Math.Sin(i / 11.0), ymax: 60.0 + 20.0 * Math.Sin(i / 900.0) + 10.0 * Math.Sin(i / 7.0)))
			.ToList();

		var expected = points
			.GroupBy(point => Math.Floor(point.x))
			.ToDictionary(column => column.Key, column => (top: column.Min(point => 100.0 - point.ymax), bottom: column.Max(point => 100.0 - point.ymin)));

		// Act

		var drawn = Subpaths(Outline(points)).Should().ContainSingle().Subject;

		// Assert

		using var _ = new AssertionScope();

		drawn.Should().HaveCountLessThanOrEqualTo(8 * 100 + 8);
		drawn.GroupBy(point => Math.Floor(point.x))
			.ToDictionary(column => column.Key, column => (top: column.Min(point => point.y), bottom: column.Max(point => point.y)))
			.Should().Equal(expected);
	}

	public static TheoryData<string, Func<LongSeries.Sample[], IPlotContext>> Outlines => new()
	{
		{ "area", source => PlotContext.Build(source, s => s.At, s => s.Pressure).Scale_X_Instant().Geom_Area().Style() },
		{ "ribbon", source => PlotContext.Build(source, s => s.At, s => s.Pressure).Scale_X_Instant().Panel(panel => panel.Geom_Ribbon(ymin: s => s.Pressure - 0.05, ymax: s => s.Pressure + 0.05)).Style() }
	};

	[Theory]
	[MemberData(nameof(Outlines))]
	public async Task ThirtyDaysOfAnOutlineDrawWithinEightVerticesPerPixelColumnOfThePlotArea(string geom, Func<LongSeries.Sample[], IPlotContext> build)
	{
		// Arrange

		var plot = build(LongSeries.Generate(LongSeries.ThirtyDays));

		// Act

		var svg = await plot.AsStringAsync(width: 700);

		// Assert

		LongSeries.LongestPath(svg).Should().BeInRange(100, (int)(8 * PlotAreaWidth(svg)) + 8, geom);
	}

	// The default stroke width of Geom_Line.
	private const double LineStroke = 1.07;

	private static IEnumerable<(double x, double y)> Along(int from, int to)
		=> Enumerable.Range(from, to - from + 1).Select(px => ((double)px, 50.0));

	[Fact]
	public void ALongStretchOutsideThePlotAreaLeavesOneNeighbourOnEachSide()
	{
		// Arrange — the plot area spans pixels 0 to 100.

		var points = Along(-50, -1).Concat([(10, 40), (20, 60), (30, 50)]).Concat(Along(101, 150));

		// Act

		var d = Stroke(points);

		// Assert

		d.Should().Be(" M -1 50 L 10 60 L 20 40 L 30 50 L 101 50");
	}

	[Fact]
	public void PointsOnTheEdgeOfThePlotAreaAreInside()
	{
		// Arrange

		var points = Along(-50, 0).Concat(Along(100, 150));

		// Act

		var drawn = Subpaths(Stroke(points)).Should().ContainSingle().Subject;

		// Assert

		drawn.Select(point => point.x).Should().Equal(-1, 0, 100, 101);
	}

	[Fact]
	public void AShortStretchOutsideIsDrawnAsItIs()
	{
		// Arrange

		var points = Along(-4, -1).Concat([(10, 40), (20, 60)]).Concat(Along(101, 104));

		// Act

		var drawn = Subpaths(Stroke(points)).Should().ContainSingle().Subject;

		// Assert

		drawn.Should().HaveCount(10);
	}

	[Fact]
	public void ALineThatLeavesKeepsTheFirstPointOutsideAndNothingAfterIt()
	{
		// Arrange

		var points = Along(90, 150);

		// Act

		var drawn = Subpaths(Stroke(points)).Should().ContainSingle().Subject;

		// Assert

		drawn.Select(point => point.x).Should().Equal([.. Enumerable.Range(90, 12).Select(px => (double)px)]);
	}

	[Fact]
	public void AMarginKeepsThatMuchBeyondEachEdge()
	{
		// Arrange

		var points = Along(-300, 400);

		// Act

		var drawn = Subpaths(Stroke(points, margin: 100)).Should().ContainSingle().Subject;

		// Assert — the margin itself, and one neighbour beyond it.

		drawn.Select(point => point.x).Should().Equal([.. Enumerable.Range(-101, 303).Select(px => (double)px)]);
	}

	[Fact]
	public void AnAreaKeepsOneNeighbourOnEachSideAlongBothEdges()
	{
		// Arrange

		var points = Enumerable.Range(-50, 201).Select(px => ((double)px, 20.0, 60.0));

		// Act

		var drawn = Subpaths(Outline(points)).Should().ContainSingle().Subject;

		// Assert — 101 columns inside, plus a neighbour on each side, along the upper edge and back along the lower.

		using var _ = new AssertionScope();

		drawn.Should().HaveCount(2 * 103);
		drawn.Select(point => point.x).Should().OnlyContain(px => px >= -1 && px <= 101);
	}

	[Theory]
	[InlineData(0, 2 * 1440)]
	[InlineData(10 * 1440, 2 * 1440)]
	[InlineData(28 * 1440, 2 * 1440)]
	[InlineData(15 * 1440, 60)]
	[InlineData(15 * 1440, 43_200)]
	public async Task AnyViewOfThirtyDaysDrawsWithinFourVerticesPerPixelColumnAndReachesBothEdges(int fromMinute, int minutes)
	{
		// Arrange

		var source = LongSeries.Generate(LongSeries.ThirtyDays);
		var plot = LongSeries.GravityDetail(source);
		var from = LongSeries.Pitch + Duration.FromMinutes(fromMinute);

		plot.SetXView(from, from + Duration.FromMinutes(minutes));

		// Act

		var svg = await plot.AsStringAsync(width: 700);

		// Assert — the extent is the plot area widened by the line's stroke; one point lies beyond it.

		var area = Regex.Match(svg, "-area\">\\s*<rect x=\"([^\"]*)\" y=\"[^\"]*\" width=\"([^\"]*)\"");
		var left = double.Parse(area.Groups[1].Value, CultureInfo.InvariantCulture);
		var width = double.Parse(area.Groups[2].Value, CultureInfo.InvariantCulture);
		var drawn = Regex.Matches(svg, " d=\"([^\"]*)\"").Select(match => Subpaths(match.Groups[1].Value).SelectMany(subpath => subpath).ToList()).MaxBy(points => points.Count)!;
		var dataReachesLeft = fromMinute > 0;
		var dataReachesRight = fromMinute + minutes < LongSeries.ThirtyDays;

		using var _ = new AssertionScope();

		drawn.Should().HaveCountLessThanOrEqualTo((int)(4 * width) + 4).And.HaveCountGreaterThan(50);
		drawn.Count(point => point.x < left - LineStroke).Should().Be(dataReachesLeft ? 1 : 0);
		drawn.Count(point => point.x > left + width + LineStroke).Should().Be(dataReachesRight ? 1 : 0);
	}

	[Fact]
	public void ReadingsAndStepsOnThirtyDaysComeFromEverySample()
	{
		// Arrange

		var source = LongSeries.Generate(LongSeries.ThirtyDays);
		var context = PlotContext.Build(source, s => s.At, s => s.Temperature)
			.Scale_X_Instant()
			.Geom_Line(inspect: new("Temperature", s => s.Temperature.ToString("0.000", CultureInfo.InvariantCulture)));
		int[] minutes = [0, 1, 12_345, 12_346, 30_001, 43_199];

		context.Style();
		context.Render();

		// Act

		var series = context.Panels.SelectMany(panel => panel.Geoms).SelectMany(geom => geom.InspectSeries()).Should().ContainSingle().Subject;

		// Assert

		using var _ = new AssertionScope();

		series.Count.Should().Be(source.Length);

		foreach (var minute in minutes)
		{
			var at = (double)source[minute].At.ToUnixTimeMilliseconds();
			var reading = series.Read(at + 10_000);

			reading.Sample.Should().Be(at);
			reading.Value.Should().Be(source[minute].Temperature.ToString("0.000", CultureInfo.InvariantCulture));

			if (minute > 0)
			{
				series.Before(at).Should().Be(at - 60_000);
			}

			if (minute < source.Length - 1)
			{
				series.After(at).Should().Be(at + 60_000);
			}
		}
	}

	[Fact]
	public void ACrowdedStretchWhoseStrokeStillOverlapsThePlotAreaIsKept()
	{
		// Arrange — one pixel left of the plot area, under a stroke four pixels wide.

		// A path holds one point per x, so the stretch leans by a sixteenth of a pixel a point.
		(double x, double y)[] points = [At(-20, 10), At(-19, 30), At(-18, 50), At(-17, 70), At(-16, 90)];

		// Act

		var drawn = Subpaths(Stroke(points, strokeWidth: 4)).Should().ContainSingle().Subject;

		// Assert

		using var _ = new AssertionScope();

		drawn[0].Should().Be((-1.25, 90.0));
		drawn[^1].Should().Be((-1.0, 10.0));
		drawn.Should().HaveCountGreaterThan(1);
	}

	private static readonly (double x, double y)[] crowded = [.. Enumerable.Range(0, 12).Select(i => (i / 16.0, 10.0 + 5.0 * (i % 3)))];

	[Fact]
	public void ShapesOfOtherGeomsAreWrittenPointForPoint()
	{
		// Arrange

		// Act

		var drawn = Subpaths(Stroke(crowded, thinned: false)).Should().ContainSingle().Subject;

		// Assert

		drawn.Should().HaveCount(crowded.Length);
	}

	[Fact]
	public void OutsideCartesianCoordinatesNothingIsThinned()
	{
		// Arrange

		// Act

		var drawn = Subpaths(Stroke(crowded.Concat(Along(101, 150)), cartesian: false)).Should().ContainSingle().Subject;

		// Assert

		drawn.Should().HaveCount(crowded.Length + 50);
	}

	[Fact]
	public async Task ADensePolarLineKeepsEveryPoint()
	{
		// Arrange

		var points = Enumerable.Range(0, 20_000).Select(i => (X: i / 20_000.0, Y: 1.0 + 0.5 * Math.Sin(i / 300.0))).ToArray();
		var plot = PlotContext.Build(points, p => p.X, p => p.Y).Coord_Polar().Geom_Line().Style();

		// Act

		var svg = await plot.AsStringAsync();

		// Assert

		LongSeries.LongestPath(svg).Should().BeGreaterThanOrEqualTo(points.Length);
	}

	[Theory]
	[InlineData(typeof(Geoms.Line.Line<int, double, double>), true)]
	[InlineData(typeof(Geoms.Area.Area<int, double, double>), true)]
	[InlineData(typeof(Geoms.Ribbon.Ribbon<int, double, double>), true)]
	[InlineData(typeof(Geoms.RidgeLine.RidgeLine<int, double, double>), false)]
	[InlineData(typeof(Geoms.Violin.Violin<int, double, double>), false)]
	public void OnlyLinesAreasAndRibbonsAskForThinning(Type geom, bool thinned)
	{
		// Arrange

		var property = geom.GetProperty(nameof(IGeom.Thinned))!;

		// Act

		var overridden = property.DeclaringType != typeof(Geom<int, double, double>);

		// Assert

		overridden.Should().Be(thinned);
	}
}
