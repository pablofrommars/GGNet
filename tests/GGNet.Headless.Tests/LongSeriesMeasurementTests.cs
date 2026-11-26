using System.Diagnostics;
using System.Text;

namespace GGNet.Headless.Tests;

// Measures what the dashboard's plots cost at five and thirty days of per-minute data. Opt-in:
// GGNET_MEASURE=1 runs it and GGNET_MEASURE_LABEL names the section it writes in
// LongSeriesMeasurements.md; GGNET_MEASURE_DUMP names a directory that receives each SVG. Times
// are single runs on the machine at hand; sizes and counts are deterministic.
public class LongSeriesMeasurementTests
{
	private sealed record Measurement(string Plot, int Points, double ExportMs, double TrainMs, double ShapeMs, int Bytes, int Vertices, int LongestPath, int Rects);

	private static string ResultsPath([CallerFilePath] string path = "")
		=> Path.Combine(Path.GetDirectoryName(path)!, "LongSeriesMeasurements.md");

	private static async Task<Measurement> Measure(string name, int points, double width, Func<IReadOnlyList<LongSeries.Sample>, PlotContext<LongSeries.Sample, Instant, double>> build)
	{
		var source = LongSeries.Generate(points);
		var context = build(source);

		var watch = Stopwatch.StartNew();
		var svg = await context.AsStringAsync(width: width);
		var export = watch.Elapsed.TotalMilliseconds;

		if (Environment.GetEnvironmentVariable("GGNET_MEASURE_DUMP") is { Length: > 0 } dump)
		{
			Directory.CreateDirectory(dump);
			await File.WriteAllTextAsync(Path.Combine(dump, $"{name.Replace(' ', '-').Replace(",", string.Empty, StringComparison.Ordinal)}.{points}.svg"), svg, TestContext.Current.CancellationToken);
		}

		var geoms = context.Panels.SelectMany(panel => panel.Geoms).ToList();

		foreach (var geom in geoms)
		{
			geom.Clear();
		}

		watch.Restart();
		foreach (var geom in geoms)
		{
			geom.Train();
		}
		var train = watch.Elapsed.TotalMilliseconds;

		watch.Restart();
		foreach (var geom in geoms)
		{
			geom.Shape();
		}
		var shape = watch.Elapsed.TotalMilliseconds;

		return new(name, points, export, train, shape, Encoding.UTF8.GetByteCount(svg), LongSeries.PathVertices(svg), LongSeries.LongestPath(svg), LongSeries.Rects(svg));
	}

	private static string Section(string label, IReadOnlyList<Measurement> measurements)
	{
		var text = new StringBuilder();

		text.Append(CultureInfo.InvariantCulture, $"## {label}\n\n");
		text.Append("| Plot | Points | SVG bytes | Path vertices | Longest path | `<rect>` | Export ms | Train ms | Shape ms |\n");
		text.Append("|---|---:|---:|---:|---:|---:|---:|---:|---:|\n");

		foreach (var m in measurements)
		{
			text.Append(CultureInfo.InvariantCulture, $"| {m.Plot} | {m.Points} | {m.Bytes} | {m.Vertices} | {m.LongestPath} | {m.Rects} | {m.ExportMs:0} | {m.TrainMs:0} | {m.ShapeMs:0} |\n");
		}

		return text.ToString();
	}

	private static string Replace(string document, string label, string section)
	{
		var start = document.IndexOf($"## {label}\n", StringComparison.Ordinal);

		if (start < 0)
		{
			return document.TrimEnd('\n') + "\n\n" + section;
		}

		var next = document.IndexOf("\n## ", start + 1, StringComparison.Ordinal);

		return document[..start] + section + (next < 0 ? string.Empty : document[next..]);
	}

	[Fact]
	public async Task RecordsTheCostOfTheDashboardPlots()
	{
		// Arrange

		Assert.SkipUnless(Environment.GetEnvironmentVariable("GGNET_MEASURE") == "1", "GGNET_MEASURE is not set to 1");

		var label = Environment.GetEnvironmentVariable("GGNET_MEASURE_LABEL") ?? "Current";
		var measurements = new List<Measurement>();

		// Act

		foreach (var points in new[] { LongSeries.FiveDays, LongSeries.ThirtyDays })
		{
			measurements.Add(await Measure("Overview", points, 720, LongSeries.Overview));
			measurements.Add(await Measure("Gravity detail", points, 700, LongSeries.GravityDetail));
			measurements.Add(await Measure("Temperature detail", points, 700, source => LongSeries.TemperatureDetail(source)));
			measurements.Add(await Measure("Temperature detail, relays as runs", points, 700, source => LongSeries.TemperatureDetail(source, runs: true)));
			measurements.Add(await Measure("Temperature detail, no relays", points, 700, source => LongSeries.TemperatureDetail(source, relays: false)));
			measurements.Add(await Measure("Pressure detail", points, 700, LongSeries.PressureDetail));
		}

		var path = ResultsPath();
		var document = File.Exists(path) ? await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken) : "# Long series measurements\n";

		await File.WriteAllTextAsync(path, Replace(document, label, Section(label, measurements)), TestContext.Current.CancellationToken);

		// Assert

		measurements.Should().OnlyContain(m => m.Bytes > 0);
	}
}
