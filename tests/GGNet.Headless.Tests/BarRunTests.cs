using GGNet.Readings;
using GGNet.Shapes;

namespace GGNet.Headless.Tests;

public class BarRunTests
{
	public sealed record Row(double X, double Y, string Series = "A");

	private static readonly Row[] states = [new(0, 1), new(1, 1), new(2, 1), new(3, 0), new(4, 0), new(5, 1), new(6, 1)];

	private static List<Rectangle> Rectangles<T, TX>(PlotContext<T, TX, double> context)
		where TX : struct
	{
		context.Style();
		context.Render();

		return [.. context.Panels.SelectMany(panel => panel.Geoms).SelectMany(geom => geom.Layer).Select(shape => shape.Value).OfType<Rectangle>()];
	}

	private static IReadOnlyList<ISeriesIndex> Series<T, TX>(PlotContext<T, TX, double> context)
		where TX : struct
	{
		context.Style();
		context.Render();

		return [.. context.Panels.SelectMany(panel => panel.Geoms).SelectMany(geom => geom.InspectSeries())];
	}

	private static int Runs(LongSeries.Sample[] source, Func<LongSeries.Sample, bool> on)
	{
		var runs = 1;

		for (var i = 1; i < source.Length; i++)
		{
			if (on(source[i]) != on(source[i - 1]))
			{
				runs++;
			}
		}

		return runs;
	}

	[Fact]
	public void ConsecutiveEqualSamplesDrawAsOneRectangleFromFirstLeftEdgeToLastRightEdge()
	{
		// Arrange

		var context = PlotContext.Build(states, row => row.X, row => row.Y).Geom_Bar(width: 0.5, runs: true);

		// Act

		var rectangles = Rectangles(context);

		// Assert

		rectangles.Select(r => (r.X, r.Width, r.Height)).Should().Equal(
			(-0.25, 2.5, 1.0),
			(2.75, 1.5, 0.0),
			(4.75, 1.5, 1.0));
	}

	[Fact]
	public void WithoutTheOptionEverySampleKeepsItsOwnRectangle()
	{
		// Arrange

		var context = PlotContext.Build(states, row => row.X, row => row.Y).Geom_Bar(width: 0.5);

		// Act

		var rectangles = Rectangles(context);

		// Assert

		rectangles.Should().HaveCount(states.Length);
	}

	[Theory]
	[InlineData(PositionAdjustment.Stack)]
	[InlineData(PositionAdjustment.Dodge)]
	public void ThirtyDaysOfRelayStateDrawOneRectanglePerRun(PositionAdjustment position)
	{
		// Arrange

		var source = LongSeries.Generate(LongSeries.ThirtyDays);
		var context = PlotContext.Build(source, s => s.At, s => s.Cooling ? -1.0 : 0.0)
			.Scale_X_Instant()
			.Geom_Bar(position: position, runs: true);

		// Act

		var rectangles = Rectangles(context);

		// Assert

		rectangles.Should().HaveCount(Runs(source, s => s.Cooling)).And.HaveCountLessThan(1_000);
	}

	[Fact]
	public void StackedSeriesMergePerSeriesAndBreakWhereEitherChanges()
	{
		// Arrange

		Row[] rows =
		[
			new(0, 1, "A"), new(0, 2, "B"),
			new(1, 1, "A"), new(1, 2, "B"),
			new(2, 1, "A"), new(2, 3, "B"),
		];
		var context = PlotContext.Build(rows, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["#111111", "#222222"], guide: false)
			.Geom_Bar(width: 1.0, runs: true);

		// Act

		var rectangles = Rectangles(context);

		// Assert — B sits at the bottom of each stack and A on top of it, so A's run breaks when B grows.

		rectangles.Select(r => (r.X, r.Y, r.Width, r.Height)).Should().BeEquivalentTo(
		[
			(-0.5, 0.0, 2.0, 2.0),
			(-0.5, 2.0, 2.0, 1.0),
			(1.5, 0.0, 1.0, 3.0),
			(1.5, 3.0, 1.0, 1.0),
		]);
	}

	[Fact]
	public void AStackedSeriesKeepsItsRunWhileAnotherComesAndGoes()
	{
		// Arrange — A is -1 at every x; B is +1 at every other x and absent between.

		Row[] rows =
		[
			new(0, -1, "A"), new(0, 1, "B"),
			new(1, -1, "A"),
			new(2, -1, "A"), new(2, 1, "B"),
			new(3, -1, "A"),
			new(4, -1, "A"), new(4, 1, "B"),
			new(5, -1, "A"),
		];
		var context = PlotContext.Build(rows, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["#111111", "#222222"], guide: false)
			.Geom_Bar(width: 1.0, runs: true);

		// Act

		var rectangles = Rectangles(context);

		// Assert

		rectangles.Select(r => (r.Aesthetic.Fill, r.X, r.Y, r.Width, r.Height)).Should().BeEquivalentTo(
		[
			("#111111", -0.5, -1.0, 6.0, 1.0),
			("#222222", -0.5, 0.0, 1.0, 1.0),
			("#222222", 1.5, 0.0, 1.0, 1.0),
			("#222222", 3.5, 0.0, 1.0, 1.0),
		]);
	}

	[Fact]
	public void DodgedBarsSharingAPositionAreNotMerged()
	{
		// Arrange

		Row[] rows =
		[
			new(0, 1, "A"), new(0, 2, "B"),
			new(1, 1, "A"), new(1, 2, "B"),
		];
		var context = PlotContext.Build(rows, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["#111111", "#222222"], guide: false)
			.Geom_Bar(position: PositionAdjustment.Dodge, runs: true);

		// Act

		var rectangles = Rectangles(context);

		// Assert

		rectangles.Should().HaveCount(4);
	}

	[Theory]
	[InlineData(InspectPolicy.Containing)]
	[InlineData(InspectPolicy.Step)]
	public void ReadingsAreTheSameWithAndWithoutRuns(InspectPolicy policy)
	{
		// Arrange

		var source = LongSeries.Generate(LongSeries.FiveDays);
		Inspect<LongSeries.Sample> inspect = new("Cooling", s => s.Cooling ? "on" : "off", policy);

		PlotContext<LongSeries.Sample, Instant, double> Build(bool runs)
			=> PlotContext.Build(source, s => s.At, s => s.Cooling ? -1.0 : 0.0)
				.Scale_X_Instant()
				.Geom_Bar(position: PositionAdjustment.Dodge, runs: runs, inspect: inspect);

		// Inside an on run, inside an off run, on both boundaries of a run, before and after the data.
		double[] minutes = [70, 70.4, 10, 59.5, 60, 79.5, 80, -500, LongSeries.FiveDays + 500];
		var cursors = minutes.Select(m => (double)(LongSeries.Pitch + Duration.FromSeconds(m * 60)).ToUnixTimeMilliseconds()).ToArray();

		// Act

		var plain = Series(Build(runs: false))[0];
		var merged = Series(Build(runs: true))[0];

		// Assert

		cursors.Select(merged.Read).Should().BeEquivalentTo(cursors.Select(plain.Read), options => options.WithStrictOrdering());
		cursors.Select(plain.Read).Select(reading => reading.Value).Distinct().Should().HaveCountGreaterThan(1);
	}

	public static TheoryData<string, Func<PlotContext<Row, double, double>, PlotContext<Row, double, double>>> Overloads => new()
	{
		{ "context", context => context.Geom_Bar(width: 0.5, runs: true) },
		{ "context source", context => context.Geom_Bar(states, row => row.X, row => row.Y, width: 0.5, runs: true) },
		{ "panel", context => context.Panel(panel => panel.Geom_Bar(width: 0.5, runs: true)) },
		{ "panel source", context => context.Panel(panel => panel.Geom_Bar(states, row => row.X, row => row.Y, width: 0.5, runs: true)) }
	};

	[Theory]
	[MemberData(nameof(Overloads))]
	public void EveryOverloadForwardsRunsAndStillInheritsTheFillScale(string overload, Func<PlotContext<Row, double, double>, PlotContext<Row, double, double>> add)
	{
		// Arrange

		var context = add(PlotContext.Build(states, row => row.X, row => row.Y)
			.Scale_Fill_Discrete(row => row.Series, ["#111111"], guide: false));

		// Act

		var rectangles = Rectangles(context);

		// Assert

		using var _ = new AssertionScope(overload);

		rectangles.Should().HaveCount(3);
		rectangles.Should().OnlyContain(r => r.Aesthetic.Fill == "#111111");
	}

	[Fact]
	public void EveryGeomBarOverloadIsCovered()
	{
		// Arrange

		// Act

		var overloads = typeof(BuilderExtensions).GetMethods().Where(method => method.Name == "Geom_Bar").ToList();

		// Assert

		overloads.Should().HaveCount(Overloads.Count).And.OnlyContain(method => method.GetParameters().Any(parameter => parameter.Name == "runs"));
	}
}
