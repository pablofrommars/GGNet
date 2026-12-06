namespace GGNet;

using Exceptions;
using Geoms.Area;
using Scales;

public static partial class BuilderExtensions
{
	/// <summary>
	/// Adds an area layer: the region between a baseline (zero by default) and y, filled per series.
	/// </summary>
	/// <param name="source">Items to plot; one outline vertex per item.</param>
	/// <param name="x">Position along x, in x-axis data units. Defaults to the plot's x selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="y">Position along y, in y-axis data units. Defaults to the plot's y selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="fillBy">Data-driven fill: participates in the fill scale and the legend. Build with <c>Scale_Fill_Discrete</c>/<c>_Continuous</c>.</param>
	/// <param name="onclick">Per-item click handler.</param>
	/// <param name="onmouseover">Per-item hover handler; setting it disables the default tooltip hover.</param>
	/// <param name="onmouseout">Per-item hover-end handler.</param>
	/// <param name="tooltip">Tooltip content per item, shown on hover at the hovered vertex when no explicit hover handlers are set.</param>
	/// <param name="fill">Constant fill for the whole layer; with <paramref name="fillBy"/> set it still colors other aesthetics’ legend swatches.</param>
	/// <param name="fillOpacity">Fill opacity, 0–1.</param>
	/// <param name="position"><c>Stack</c> piles series on a common baseline; <c>Identity</c> overlays them.</param>
	/// <param name="scale">Whether this layer trains the (x, y) position scales; default trains both.</param>
	/// <param name="baseline">Where the fill ends below the curve. <c>AreaBaseline.Zero</c> (default) fills to zero and trains y to include it; <c>AreaBaseline.PanelEdge</c> fills to the panel's lower edge at any y range, zoomed or panned, and trains y by the data only; <c>AreaBaseline.At(value)</c> fills to a fixed y value on a numeric y axis and trains y to include it. Anything but zero requires <c>position: Identity</c>.</param>
	/// <param name="fillOpacityBottom">Fill opacity at the panel's lower edge, 0–1. When set, <paramref name="fillOpacity"/> applies at the panel's upper edge and the fill fades vertically between the two over the height of the panel that holds the layer, in the one <paramref name="fill"/> color. Null (default) fills uniformly.</param>
	/// <param name="inherit">Resolve missing aesthetic mappings from the plot when this layer is added. Explicit mappings win. With an explicit source, an incompatible inherited row type throws; supply an explicit mapping or set <c>inherit: false</c>. Does not inherit selectors for an explicit source.</param>
	/// <param name="inspect">Joins this layer to the crosshair readout of an interactive plot: the series name, its value text and how a reading is looked up at the cursor. Changes nothing that is drawn, and has no effect without <c>Crosshair</c>.</param>
	public static PanelFactory<T1, TX1, TY1> Geom_Area<T1, TX1, TY1, T2>(
	  this PanelFactory<T1, TX1, TY1> panel,
	  IReadOnlyList<T2> source,
	  Func<T2, TX1>? x = null,
	  Func<T2, TY1>? y = null,
	  IAestheticMapping<T2, string>? fillBy = null,
	  Func<T2, MouseEventArgs, Task>? onclick = null,
	  Func<T2, MouseEventArgs, Task>? onmouseover = null,
	  Func<T2, MouseEventArgs, Task>? onmouseout = null,
	  Func<T2, RenderFragment>? tooltip = null,
	  string fill = "#23d0fc", double fillOpacity = 1.0,
	  PositionAdjustment position = PositionAdjustment.Identity,
	  (bool x, bool y)? scale = null,
	  AreaBaseline baseline = default, double? fillOpacityBottom = null,
	  bool inherit = true, Inspect<T2>? inspect = null)
	  where TX1 : struct
	  where TY1 : struct
	{
		inspect?.RequireSampled(nameof(Geom_Area));

		if (baseline != AreaBaseline.Zero && position != PositionAdjustment.Identity)
		{
			throw new GGNetUserException("Geom_Area: baseline applies to position: Identity; stacked series pile from zero");
		}

		if (baseline.Value is not null && typeof(TY1) != typeof(double))
		{
			throw new GGNetUserException("Geom_Area: AreaBaseline.At needs a numeric (double) y axis; use AreaBaseline.PanelEdge or AreaBaseline.Zero");
		}

		fillBy = ResolveMapping(fillBy, panel.Context.Aesthetics.Fill, inherit, nameof(fillBy));

		panel.AddTyped(() =>
		{
			var geom = new Area<T2, TX1, TY1>(source, x, y, fillBy, tooltip, position, scale)
			{
				OnClick = onclick,
				OnMouseOver = onmouseover,
				Inspect = inspect,
				OnMouseOut = onmouseout,
				Aesthetic = new()
				{
					Fill = fill,
					FillOpacity = fillOpacity
				},
				Baseline = baseline,
				FillOpacityBottom = fillOpacityBottom
			};

			return geom;
		});

		return panel;
	}

	/// <summary>
	/// Adds an area layer: the region between a baseline (zero by default) and y, filled per series.
	/// </summary>
	/// <param name="source">Items to plot; one outline vertex per item.</param>
	/// <param name="x">Position along x, in x-axis data units. Defaults to the plot's x selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="y">Position along y, in y-axis data units. Defaults to the plot's y selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="fillBy">Data-driven fill: participates in the fill scale and the legend. Build with <c>Scale_Fill_Discrete</c>/<c>_Continuous</c>.</param>
	/// <param name="onclick">Per-item click handler.</param>
	/// <param name="onmouseover">Per-item hover handler; setting it disables the default tooltip hover.</param>
	/// <param name="onmouseout">Per-item hover-end handler.</param>
	/// <param name="tooltip">Tooltip content per item, shown on hover at the hovered vertex when no explicit hover handlers are set.</param>
	/// <param name="fill">Constant fill for the whole layer; with <paramref name="fillBy"/> set it still colors other aesthetics’ legend swatches.</param>
	/// <param name="fillOpacity">Fill opacity, 0–1.</param>
	/// <param name="position"><c>Stack</c> piles series on a common baseline; <c>Identity</c> overlays them.</param>
	/// <param name="scale">Whether this layer trains the (x, y) position scales; default trains both.</param>
	/// <param name="baseline">Where the fill ends below the curve. <c>AreaBaseline.Zero</c> (default) fills to zero and trains y to include it; <c>AreaBaseline.PanelEdge</c> fills to the panel's lower edge at any y range, zoomed or panned, and trains y by the data only; <c>AreaBaseline.At(value)</c> fills to a fixed y value on a numeric y axis and trains y to include it. Anything but zero requires <c>position: Identity</c>.</param>
	/// <param name="fillOpacityBottom">Fill opacity at the panel's lower edge, 0–1. When set, <paramref name="fillOpacity"/> applies at the panel's upper edge and the fill fades vertically between the two over the height of the panel that holds the layer, in the one <paramref name="fill"/> color. Null (default) fills uniformly.</param>
	/// <param name="inherit">Resolve missing aesthetic mappings from the plot when this layer is added. Explicit mappings win. With an explicit source, an incompatible inherited row type throws; supply an explicit mapping or set <c>inherit: false</c>. Does not inherit selectors for an explicit source.</param>
	/// <param name="inspect">Joins this layer to the crosshair readout of an interactive plot: the series name, its value text and how a reading is looked up at the cursor. Changes nothing that is drawn, and has no effect without <c>Crosshair</c>.</param>
	public static PlotContext<T1, TX1, TY1> Geom_Area<T1, TX1, TY1, T2>(
	  this PlotContext<T1, TX1, TY1> context,
	  IReadOnlyList<T2> source,
	  Func<T2, TX1>? x = null,
	  Func<T2, TY1>? y = null,
	  IAestheticMapping<T2, string>? fillBy = null,
	  Func<T2, MouseEventArgs, Task>? onclick = null,
	  Func<T2, MouseEventArgs, Task>? onmouseover = null,
	  Func<T2, MouseEventArgs, Task>? onmouseout = null,
	  Func<T2, RenderFragment>? tooltip = null,
	  string fill = "#23d0fc", double fillOpacity = 1.0,
	  PositionAdjustment position = PositionAdjustment.Identity,
	  (bool x, bool y)? scale = null,
	  AreaBaseline baseline = default, double? fillOpacityBottom = null,
	  bool inherit = true, Inspect<T2>? inspect = null)
	  where TX1 : struct
	  where TY1 : struct
	{
		context.Default_Panel().Geom_Area(source, x, y, fillBy, onclick, onmouseover, onmouseout, tooltip, fill, fillOpacity, position, scale, baseline, fillOpacityBottom, inherit: inherit, inspect: inspect);

		return context;
	}

	/// <summary>
	/// Adds an area layer: the region between a baseline (zero by default) and y, filled per series.
	/// </summary>
	/// <param name="x">Position along x, in x-axis data units. Defaults to the plot's x selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="y">Position along y, in y-axis data units. Defaults to the plot's y selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="fillBy">Data-driven fill: participates in the fill scale and the legend. Build with <c>Scale_Fill_Discrete</c>/<c>_Continuous</c>.</param>
	/// <param name="onclick">Per-item click handler.</param>
	/// <param name="onmouseover">Per-item hover handler; setting it disables the default tooltip hover.</param>
	/// <param name="onmouseout">Per-item hover-end handler.</param>
	/// <param name="tooltip">Tooltip content per item, shown on hover at the hovered vertex when no explicit hover handlers are set.</param>
	/// <param name="fill">Constant fill for the whole layer; with <paramref name="fillBy"/> set it still colors other aesthetics’ legend swatches.</param>
	/// <param name="fillOpacity">Fill opacity, 0–1.</param>
	/// <param name="position"><c>Stack</c> piles series on a common baseline; <c>Identity</c> overlays them.</param>
	/// <param name="scale">Whether this layer trains the (x, y) position scales; default trains both.</param>
	/// <param name="baseline">Where the fill ends below the curve. <c>AreaBaseline.Zero</c> (default) fills to zero and trains y to include it; <c>AreaBaseline.PanelEdge</c> fills to the panel's lower edge at any y range, zoomed or panned, and trains y by the data only; <c>AreaBaseline.At(value)</c> fills to a fixed y value on a numeric y axis and trains y to include it. Anything but zero requires <c>position: Identity</c>.</param>
	/// <param name="fillOpacityBottom">Fill opacity at the panel's lower edge, 0–1. When set, <paramref name="fillOpacity"/> applies at the panel's upper edge and the fill fades vertically between the two over the height of the panel that holds the layer, in the one <paramref name="fill"/> color. Null (default) fills uniformly.</param>
	/// <param name="inherit">Resolve missing aesthetic mappings from the plot when this layer is added. Explicit mappings win. With an explicit source, an incompatible inherited row type throws; supply an explicit mapping or set <c>inherit: false</c>. Does not inherit selectors for an explicit source.</param>
	/// <param name="inspect">Joins this layer to the crosshair readout of an interactive plot: the series name, its value text and how a reading is looked up at the cursor. Changes nothing that is drawn, and has no effect without <c>Crosshair</c>.</param>
	public static PanelFactory<T, TX, TY> Geom_Area<T, TX, TY>(
	  this PanelFactory<T, TX, TY> panel,
	  Func<T, TX>? x = null,
	  Func<T, TY>? y = null,
	  IAestheticMapping<T, string>? fillBy = null,
	  Func<T, MouseEventArgs, Task>? onclick = null,
	  Func<T, MouseEventArgs, Task>? onmouseover = null,
	  Func<T, MouseEventArgs, Task>? onmouseout = null,
	  Func<T, RenderFragment>? tooltip = null,
	  string fill = "#23d0fc", double fillOpacity = 1.0,
	  PositionAdjustment position = PositionAdjustment.Identity,
	  (bool x, bool y)? scale = null,
	  AreaBaseline baseline = default, double? fillOpacityBottom = null,
	  bool inherit = true, Inspect<T>? inspect = null)
	  where TX : struct
	  where TY : struct
	{
		return Geom_Area(panel, panel.Context.RequireSource(), x ?? panel.Context.Selectors.X, y ?? panel.Context.Selectors.Y, fillBy, onclick, onmouseover, onmouseout, tooltip, fill, fillOpacity, position, scale, baseline, fillOpacityBottom, inherit: inherit, inspect: inspect);
	}

	/// <summary>
	/// Adds an area layer: the region between a baseline (zero by default) and y, filled per series.
	/// </summary>
	/// <param name="x">Position along x, in x-axis data units. Defaults to the plot's x selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="y">Position along y, in y-axis data units. Defaults to the plot's y selector only when no source is supplied; required with an explicit source.</param>
	/// <param name="fillBy">Data-driven fill: participates in the fill scale and the legend. Build with <c>Scale_Fill_Discrete</c>/<c>_Continuous</c>.</param>
	/// <param name="onclick">Per-item click handler.</param>
	/// <param name="onmouseover">Per-item hover handler; setting it disables the default tooltip hover.</param>
	/// <param name="onmouseout">Per-item hover-end handler.</param>
	/// <param name="tooltip">Tooltip content per item, shown on hover at the hovered vertex when no explicit hover handlers are set.</param>
	/// <param name="fill">Constant fill for the whole layer; with <paramref name="fillBy"/> set it still colors other aesthetics’ legend swatches.</param>
	/// <param name="fillOpacity">Fill opacity, 0–1.</param>
	/// <param name="position"><c>Stack</c> piles series on a common baseline; <c>Identity</c> overlays them.</param>
	/// <param name="scale">Whether this layer trains the (x, y) position scales; default trains both.</param>
	/// <param name="baseline">Where the fill ends below the curve. <c>AreaBaseline.Zero</c> (default) fills to zero and trains y to include it; <c>AreaBaseline.PanelEdge</c> fills to the panel's lower edge at any y range, zoomed or panned, and trains y by the data only; <c>AreaBaseline.At(value)</c> fills to a fixed y value on a numeric y axis and trains y to include it. Anything but zero requires <c>position: Identity</c>.</param>
	/// <param name="fillOpacityBottom">Fill opacity at the panel's lower edge, 0–1. When set, <paramref name="fillOpacity"/> applies at the panel's upper edge and the fill fades vertically between the two over the height of the panel that holds the layer, in the one <paramref name="fill"/> color. Null (default) fills uniformly.</param>
	/// <param name="inherit">Resolve missing aesthetic mappings from the plot when this layer is added. Explicit mappings win. With an explicit source, an incompatible inherited row type throws; supply an explicit mapping or set <c>inherit: false</c>. Does not inherit selectors for an explicit source.</param>
	/// <param name="inspect">Joins this layer to the crosshair readout of an interactive plot: the series name, its value text and how a reading is looked up at the cursor. Changes nothing that is drawn, and has no effect without <c>Crosshair</c>.</param>
	public static PlotContext<T, TX, TY> Geom_Area<T, TX, TY>(
	  this PlotContext<T, TX, TY> context,
	  Func<T, TX>? x = null,
	  Func<T, TY>? y = null,
	  IAestheticMapping<T, string>? fillBy = null,
	  Func<T, MouseEventArgs, Task>? onclick = null,
	  Func<T, MouseEventArgs, Task>? onmouseover = null,
	  Func<T, MouseEventArgs, Task>? onmouseout = null,
	  Func<T, RenderFragment>? tooltip = null,
	  string fill = "#23d0fc", double fillOpacity = 1.0,
	  PositionAdjustment position = PositionAdjustment.Identity,
	  (bool x, bool y)? scale = null,
	  AreaBaseline baseline = default, double? fillOpacityBottom = null,
	  bool inherit = true, Inspect<T>? inspect = null)
	  where TX : struct
	  where TY : struct
	{
		context.Default_Panel().Geom_Area(x, y, fillBy, onclick, onmouseover, onmouseout, tooltip, fill, fillOpacity, position, scale, baseline, fillOpacityBottom, inherit: inherit, inspect: inspect);

		return context;
	}
}
