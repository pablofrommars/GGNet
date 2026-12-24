namespace GGNet.Demo.Components.Pages;

public partial class Annotations
{
	private const string MarkColor = "#2563eb";

	private const string TextColor = "#dc2626";

	private const string VLineColor = "#7c3aed";

	private const string HLineColor = "#059669";

	private const string ABLineColor = "#d97706";

	private static readonly Reading[] marked = [new(48, 1.036, "Ale")];

	private readonly RenderMode renderMode = RenderMode.Interactive;

	private readonly InteractivityOptions pan = new() { Pan = true };

	private PlotContext<Reading, double, double> staticContext = default!;

	private PlotContext<Reading, double, double> interactiveContext = default!;

	protected override void OnInitialized()
	{
		staticContext = Build("Annotation labels, static");
		interactiveContext = Build("Annotation labels, drag to pan");
	}

	private static PlotContext<Reading, double, double> Build(string title)
		=> PlotContext.Build(SampleData.Readings, r => r.Hours, r => r.Gravity)
			.Geom_Point(color: "#9ca3af")
			.Geom_Point(marked, r => r.Hours, r => r.Gravity, size: 6, color: MarkColor)
			.Geom_Text(marked, r => r.Hours, r => r.Gravity, text: r => "CHECK", anchor: Anchor.Start, color: TextColor)
			.Geom_VLine([144.0], x: h => h, label: h => "COLD CRASH", color: VLineColor)
			.Geom_HLine([1.050], y: g => g, label: g => "TARGET", color: HLineColor)
			.Geom_ABLine([(a: -0.0003, b: 1.060)], l => l.a, l => l.b, l => "TREND", color: ABLineColor)
			.Title(title)
			.XLab("Hours")
			.YLab("Specific gravity")
			.Style();
}
