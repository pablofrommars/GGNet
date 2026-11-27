using GGNet.Exceptions;

namespace GGNet;

public partial class PlotContext<T, TX, TY>
	where TX : struct
	where TY : struct
{
	/// <summary>Windows the x axis to an explicit finite data-unit range on the next render. Distinct bounds show exactly this range (no expansion); equal mapped bounds receive singleton padding. The window survives re-renders until <see cref="ResetView"/> clears it.</summary>
	/// <param name="min">Window start, in x data units.</param>
	/// <param name="max">Window end, in x data units.</param>
	public void SetXView(TX min, TX max) => Positions.X.SetView(MapView(Positions.X, min, max));

	/// <summary>Windows the y axis to an explicit finite data-unit range on the next render. Distinct bounds show exactly this range (no expansion); equal mapped bounds receive singleton padding. The window survives re-renders until <see cref="ResetView"/> clears it.</summary>
	/// <param name="min">Window start, in y data units.</param>
	/// <param name="max">Window end, in y data units.</param>
	public void SetYView(TY min, TY max) => Positions.Y.SetView(MapView(Positions.Y, min, max));

	/// <summary>The current x window in data units, lower bound first, or null when no window is set. Also null on discrete and <c>LocalDateTime</c> axes, whose windows have no exact data-unit bounds; <c>Instant</c> bounds are exact to the millisecond, and a bound a zoom or pan has taken past the range an <c>Instant</c> can hold reads as <c>Instant.MinValue</c> or <c>Instant.MaxValue</c>.</summary>
	public (TX min, TX max)? XView => ReadView(Positions.X);

	/// <summary>The current y window in data units, lower bound first, or null when no window is set. Also null on discrete axes, whose windows have no exact data-unit bounds. Under <see cref="InteractivityOptions.AutoFitY"/> this is the fitted window.</summary>
	public (TY min, TY max)? YView => ReadView(Positions.Y);

	/// <summary>Clears both axis windows; the next render falls back to the authored limits or the trained data extent.</summary>
	public void ResetView()
	{
		Positions.X.SetView(null);
		Positions.Y.SetView(null);
	}

	/// <summary>Windows the y axis to what is visible inside the current x window, with a small margin — "auto-fit y". Measures the drawn geom layers (bar baselines, ribbon bands and layered sources fit exactly; statistics stay frozen), falling back to the default source and selectors before the first render. No effect when nothing is measurable or nothing falls inside the window. Interactive plots apply it automatically after every x view change when <see cref="InteractivityOptions.AutoFitY"/> is set; hosts can call it directly (a "fit y" button, or a windowed-and-fitted headless export).</summary>
	public void FitYToXView()
	{
		var window = Positions.X.View ?? (double.NegativeInfinity, double.PositiveInfinity);

		var y = (min: double.PositiveInfinity, max: double.NegativeInfinity);

		for (var p = 0; p < Panels.Count; p++)
		{
			var geoms = Panels[p].Geoms;

			for (var g = 0; g < geoms.Count; g++)
			{
				var (gmin, gmax) = Shapes.ShapeExtents.VisibleY(geoms[g].Layer, window);

				y = (Math.Min(y.min, gmin), Math.Max(y.max, gmax));
			}
		}

		if (y.min > y.max)
		{
			y = VisibleYFromSource(window);
		}

		if (y.min > y.max)
		{
			return;
		}

		Positions.Y.SetView(Scales.PositionRange.Expand(y.min, y.max, (0.05, 0, 0.05, 0)));
	}

	private (double min, double max) VisibleYFromSource((double min, double max) window)
	{
		var y = (min: double.PositiveInfinity, max: double.NegativeInfinity);

		if (Source is null || Selectors.X is not { } x || Selectors.Y is not { } yselector)
		{
			return y;
		}

		if (Positions.X.Scales.Count == 0 && Positions.X.Factory is null)
		{
			Init();
		}

		var xscale = Positions.X.Scales.Count > 0 ? Positions.X.Scales[0] : Positions.X.Factory?.Invoke();
		var yscale = Positions.Y.Scales.Count > 0 ? Positions.Y.Scales[0] : Positions.Y.Factory?.Invoke();

		if (xscale is null || yscale is null)
		{
			return y;
		}

		for (var i = 0; i < Source.Count; i++)
		{
			var item = Source[i];

			var xv = xscale.Map(x(item));

			if (double.IsNaN(xv) || xv < window.min || xv > window.max)
			{
				continue;
			}

			var yv = yscale.Map(yselector(item));

			if (double.IsNaN(yv))
			{
				continue;
			}

			y = (Math.Min(y.min, yv), Math.Max(y.max, yv));
		}

		return y;
	}

	private (TKey min, TKey max)? ReadView<TKey>(Data.Position<TKey> position)
		where TKey : struct
	{
		if (position.View is not { } view)
		{
			return null;
		}

		if (position.Scales.Count == 0 && position.Factory is null)
		{
			Init();
		}

		var scale = position.Scales.Count > 0
			? position.Scales[0]
			: position.Factory!();

		if (!scale.InvertsExactly
			|| scale.UnmapViewBound(Math.Min(view.min, view.max)) is not { } min
			|| scale.UnmapViewBound(Math.Max(view.min, view.max)) is not { } max)
		{
			return null;
		}

		return (min, max);
	}

	private (double min, double max) MapView<TKey>(Data.Position<TKey> position, TKey min, TKey max)
		where TKey : struct
	{
		if (position.Scales.Count == 0 && position.Factory is null)
		{
			Init();
		}

		var scale = position.Scales.Count > 0
			? position.Scales[0]
			: position.Factory!();

		var view = (min: scale.Map(min), max: scale.Map(max));

		if (!double.IsFinite(view.min) || !double.IsFinite(view.max))
		{
			throw new GGNetUserException("View bounds could not be mapped; on discrete axes render once before setting a view");
		}

		return view;
	}
}
