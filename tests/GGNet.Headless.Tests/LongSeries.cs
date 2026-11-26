using GGNet.Formats;

namespace GGNet.Headless.Tests;

// A generated fermentation history, one sample per minute, and the four plots a consuming
// dashboard draws from it: an overview with three panels and three detail plots.
public static class LongSeries
{
	public const int FiveDays = 7_200;

	public const int ThirtyDays = 43_200;

	public const string Zone = "Europe/Stockholm";

	public static readonly Instant Pitch = Instant.FromUtc(2026, 10, 1, 6, 0);

	public sealed record Sample(
		Instant At,
		double Gravity,
		double Temperature,
		double TemperatureTarget,
		double Pressure,
		double PressureTarget,
		bool Cooling,
		bool Heating);

	public sealed record Threshold(double Value, string Label);

	private static readonly Threshold[] gravityThresholds = [new(1.050, "OG"), new(1.012, "FG")];

	// Cooling runs 20 minutes in every 3 hours and heating 10 minutes in every 12, so thirty days
	// hold 240 cooling runs and 60 heating runs.
	public static bool CoolingAt(int minute) => minute % 180 is >= 60 and < 80;

	public static bool HeatingAt(int minute) => minute % 720 is >= 400 and < 410;

	public static Sample[] Generate(int minutes)
	{
		var samples = new Sample[minutes];

		for (var i = 0; i < minutes; i++)
		{
			var days = i / 1440.0;

			// The targets change every five days; a NaN at each change lifts the pen.
			var stage = i / 7_200;
			var change = i > 0 && i % 7_200 == 0;

			samples[i] = new Sample(
				Pitch + Duration.FromMinutes(i),
				1.012 + 0.038 / (1.0 + Math.Exp(1.2 * (days - 4.0))) + 0.0004 * Math.Sin(i / 11.0),
				18.0 + stage + 1.5 * Math.Sin(2.0 * Math.PI * days) + 0.3 * Math.Sin(i / 7.0),
				change ? double.NaN : 18.0 + stage,
				0.6 + 0.1 * stage + 0.2 * Math.Sin(2.0 * Math.PI * days / 3.0) + 0.02 * Math.Sin(i / 5.0),
				change ? double.NaN : 0.6 + 0.1 * stage,
				CoolingAt(i),
				HeatingAt(i));
		}

		return samples;
	}

	private static PlotContext<Sample, Instant, double> Start(IReadOnlyList<Sample> source)
		=> PlotContext.Build(source, s => s.At, s => s.Gravity)
			.Scale_X_Instant(formatter: new InstantFormatter("H:mm", Zone));

	private static PanelFactory<Sample, Instant, double> Gravity(PanelFactory<Sample, Instant, double> panel)
		=> panel
			.Scale_Y_Continuous()
			.Geom_Line(color: "#2563eb")
			.Geom_HLine(gravityThresholds, t => t.Value, t => t.Label)
			.YLab("SG");

	private static PanelFactory<Sample, Instant, double> Temperature(PanelFactory<Sample, Instant, double> panel, IReadOnlyList<Sample> source)
		=> panel
			.Scale_Y_Continuous()
			.Geom_Line(source, s => s.At, s => s.Temperature, color: "#dc2626")
			.Geom_Line(source, s => s.At, s => s.TemperatureTarget, color: "#dc2626", lineType: LineType.Dotted, piecewise: true)
			.YLab("°C");

	private static PanelFactory<Sample, Instant, double> Pressure(PanelFactory<Sample, Instant, double> panel, IReadOnlyList<Sample> source)
		=> panel
			.Scale_Y_Continuous()
			.Geom_Line(source, s => s.At, s => s.Pressure, color: "#059669")
			.Geom_Line(source, s => s.At, s => s.PressureTarget, color: "#059669", lineType: LineType.Dotted, piecewise: true)
			.YLab("bar");

	public static PanelFactory<Sample, Instant, double> Relays(PanelFactory<Sample, Instant, double> panel, IReadOnlyList<Sample> source, bool runs = false)
		=> panel
			.Scale_Y_Continuous(limits: (-1, 1), hide: true)
			.Geom_Bar(source, s => s.At, s => s.Cooling ? -1.0 : 0.0, fill: "#0ea5e9", position: PositionAdjustment.Dodge, runs: runs,
				inspect: new("Cooling", s => s.Cooling ? "on" : "off", InspectPolicy.Containing))
			.Geom_Bar(source, s => s.At, s => s.Heating ? 1.0 : 0.0, fill: "#f97316", position: PositionAdjustment.Dodge, runs: runs,
				inspect: new("Heating", s => s.Heating ? "on" : "off", InspectPolicy.Containing));

	public static PlotContext<Sample, Instant, double> Overview(IReadOnlyList<Sample> source)
		=> Start(source)
			.Panel(Gravity)
			.Panel(p => Temperature(p, source))
			.Panel(p => Pressure(p, source))
			.Style();

	public static PlotContext<Sample, Instant, double> GravityDetail(IReadOnlyList<Sample> source)
		=> Start(source)
			.Panel(Gravity)
			.Style();

	public static PlotContext<Sample, Instant, double> TemperatureDetail(IReadOnlyList<Sample> source, bool relays = true, bool runs = false)
	{
		var context = Start(source).Panel(p => Temperature(p, source), height: 0.75);

		if (relays)
		{
			context = context.Panel(p => Relays(p, source, runs), height: 0.25);
		}

		return context.Style();
	}

	public static PlotContext<Sample, Instant, double> PressureDetail(IReadOnlyList<Sample> source)
		=> Start(source)
			.Panel(p => Pressure(p, source))
			.Style();

	public static int PathVertices(string svg)
		=> Regex.Matches(svg, " d=\"([^\"]*)\"").Sum(match => match.Groups[1].Value.Count(c => c is 'M' or 'L'));

	public static int LongestPath(string svg)
		=> Regex.Matches(svg, " d=\"([^\"]*)\"").Select(match => match.Groups[1].Value.Count(c => c is 'M' or 'L')).DefaultIfEmpty().Max();

	public static int Rects(string svg) => Regex.Count(svg, "<rect\\b");
}
