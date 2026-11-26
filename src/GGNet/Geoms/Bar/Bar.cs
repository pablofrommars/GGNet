using GGNet.Buffers;
using GGNet.Data;
using GGNet.Facets;
using GGNet.Readings;
using GGNet.Scales;
using GGNet.Shapes;
using GGNet.Exceptions;

namespace GGNet.Geoms.Bar;

internal sealed class Bar<T, TX, TY> : Geom<T, TX, TY>
  where TX : struct
  where TY : struct
{
	private sealed class Comparer : IComparer<(double x, List<(T item, string fill, double value)> y)>
	{
		public int Compare((double x, List<(T item, string fill, double value)> y) x, (double x, List<(T item, string fill, double value)> y) y) => x.x.CompareTo(y.x);

		public static readonly Comparer Instance = new();
	}

	private readonly SortedBuffer<(double x, List<(T item, string fill, double value)> y)> bars = new(Comparer.Instance);

	private readonly Dictionary<double, List<(T item, string fill, double value)>> index = [];

	private readonly PositionAdjustment adjustment;
	private readonly double barWidth;

	private readonly bool animated;
	private readonly bool merging;

	private readonly record struct Run(T Item, string Fill, double X, double Y, double W, double H, double AnchorX, double AnchorY, bool Mergeable, bool Continued = false);

	private List<Run> open = [];
	private List<Run> current = [];

	private bool flip;
	private Scales.Position<TX>? xPosition;

	public Bar(
	  IReadOnlyList<T> source,
	  Func<T, TX>? x,
	  Func<T, TY>? y,
	  IAestheticMapping<T, string>? fill = null,
	  Func<T, RenderFragment>? tooltip = null,
	  PositionAdjustment position = PositionAdjustment.Stack,
	  double width = 0.9,
	  bool animation = false,
	  (bool x, bool y)? scale = null,
	  bool runs = false)
	  : base(source, scale)
	{
		Selectors = new()
		{
			X = x,
			Y = y,
			Tooltip = tooltip
		};

		Aesthetics = new()
		{
			Fill = fill
		};

		adjustment = position;
		barWidth = width;

		animated = animation;
		merging = runs;
	}

	public Selectors<T, TX, TY> Selectors { get; }

	public Aesthetics<T> Aesthetics { get; }

	public Positions<T> Positions { get; } = new();

	public Func<T, MouseEventArgs, Task>? OnClick { get; set; }

	public Func<T, MouseEventArgs, Task>? OnMouseOver { get; set; }

	public Func<T, MouseEventArgs, Task>? OnMouseOut { get; set; }

	private Func<T, double, double, MouseEventArgs, Task>? onMouseOver;

	public required Elements.Rectangle Aesthetic { get; set; }

	public override void Init<T1>(Panel<T1, TX, TY> panel, Facet<T1>? facet)
	{
		base.Init(panel, facet);

		if (Selectors.X is null)
		{
			throw new GGNetUserException("X selector is required");
		}

		if (Selectors.Y is null)
		{
			throw new GGNetUserException("Y selector is required");
		}

		flip = panel.Data.Flip;
		xPosition = flip ? null : panel.X as Scales.Position<TX>;

		if (flip)
		{
			Positions.X = new PositionMapping<T, TY>(Selectors.Y, panel.Y);
			Positions.Y = new PositionMapping<T, TX>(Selectors.X, panel.X);
		}
		else
		{
			Positions.X = new PositionMapping<T, TX>(Selectors.X, panel.X);
			Positions.Y = new PositionMapping<T, TY>(Selectors.Y, panel.Y);
		}

		if (OnMouseOver is null && OnMouseOut is null && Selectors.Tooltip is not null)
		{
			onMouseOver = (item, x, y, _) =>
			{
				panel.Component?.Tooltip?.Show(
			x,
			y,
			0,
			Selectors.Tooltip(item),
			Aesthetics.Fill?.Map(item) ?? Aesthetic.Fill,
			Aesthetic.FillOpacity);

				return Task.CompletedTask;
			};

			OnMouseOut = (_, __) =>
			{
				panel.Component?.Tooltip?.Hide();

				return Task.CompletedTask;
			};
		}
		else if (OnMouseOver is not null)
		{
			onMouseOver = (item, _, __, e) => OnMouseOver(item, e);
		}
	}

	public override CoordSystem SupportedCoordSystems => CoordSystem.Cartesian;

	public override void Train(T item)
	{
		Positions.X.Train(item);
		Positions.Y.Train(item);

		Aesthetics.Fill?.Train(item);
	}

	public override void Legend()
	{
		Legend(Aesthetics.Fill, value => new Elements.Rectangle
		{
			Fill = value,
			FillOpacity = Aesthetic.FillOpacity
		});
	}

	protected override void Shape(T item)
	{
		var fill = Aesthetic.Fill;

		if (Aesthetics.Fill is not null)
		{
			fill = Aesthetics.Fill.Map(item);
			if (string.IsNullOrEmpty(fill))
			{
				return;
			}
		}

		var x = Positions.X.Map(item);
		var y = Positions.Y.Map(item);

		if (!double.IsNaN(x) && index.TryGetValue(x, out var existing))
		{
			existing.Add((item, fill, y));
			return;
		}

		var bar = new List<(T item, string fill, double value)>();
		bar.Add((item, fill, y));
		bars.Add((x, bar));

		if (!double.IsNaN(x))
		{
			index[x] = bar;
		}
	}

	private void AddRect(T item, string fill, double x, double y, double w, double h, double anchorX, double anchorY)
	{
		var aesthetic = new Elements.Rectangle
		{
			Fill = fill,
			FillOpacity = Aesthetic.FillOpacity,
			Stroke = Aesthetic.Stroke,
			StrokeWidth = Aesthetic.StrokeWidth,
		};

		Layer.Add(flip
			? new Rectangle
			{
				Classes = animated ? "animate-bar" : string.Empty,
				X = y,
				Y = x,
				Width = h,
				Height = w,
				Aesthetic = aesthetic,
				OnClick = OnClick is not null ? e => OnClick(item, e) : null,
				OnMouseOver = onMouseOver is not null ? e => onMouseOver(item, anchorY, anchorX, e) : null,
				OnMouseOut = OnMouseOut is not null ? e => OnMouseOut(item, e) : null
			}
			: new Rectangle
			{
				Classes = animated ? "animate-bar" : string.Empty,
				X = x,
				Y = y,
				Width = w,
				Height = h,
				Aesthetic = aesthetic,
				OnClick = OnClick is not null ? e => OnClick(item, e) : null,
				OnMouseOver = onMouseOver is not null ? e => onMouseOver(item, anchorX, anchorY, e) : null,
				OnMouseOut = OnMouseOut is not null ? e => OnMouseOut(item, e) : null
			});
	}

	private void Place(T item, string fill, double x, double y, double w, double h, double anchorX, double anchorY, bool mergeable)
	{
		if (merging)
		{
			current.Add(new(item, fill, x, y, w, h, anchorX, anchorY, mergeable));
		}
		else
		{
			AddRect(item, fill, x, y, w, h, anchorX, anchorY);
		}
	}

	private void AddRect(Run run) => AddRect(run.Item, run.Fill, run.X, run.Y, run.W, run.H, run.AnchorX, run.AnchorY);

	private void Close()
	{
		if (!merging)
		{
			return;
		}

		for (var k = 0; k < current.Count; k++)
		{
			var next = current[k];

			for (var o = 0; o < open.Count; o++)
			{
				var previous = open[o];

				if (!previous.Continued && previous.Mergeable && next.Mergeable && previous.Fill == next.Fill && previous.Y == next.Y && previous.H == next.H)
				{
					open[o] = previous with { Continued = true };
					current[k] = previous with { W = next.X + next.W - previous.X };
					break;
				}
			}
		}

		for (var o = 0; o < open.Count; o++)
		{
			if (!open[o].Continued)
			{
				AddRect(open[o]);
			}
		}

		(open, current) = (current, open);
		current.Clear();
	}

	private void Flush()
	{
		for (var k = 0; k < open.Count; k++)
		{
			AddRect(open[k]);
		}

		open.Clear();
	}

	private double Delta()
	{
		var delta = barWidth;

		if (bars.Count > 1)
		{
			var d = double.MaxValue;

			for (var i = 1; i < bars.Count; i++)
			{
				d = Math.Min(d, bars[i].x - bars[i - 1].x);
			}

			delta *= d;
		}

		return delta;
	}

	private void Stack()
	{
		var delta = Delta();

		for (var i = 0; i < bars.Count; i++)
		{
			var (x, y) = bars[i];

			var positive = 0.0;
			var negative = 0.0;

			for (var j = y.Count - 1; j >= 0; j--)
			{
				var (item, fill, value) = y[j];

				if (value >= 0)
				{
					Place(item, fill, x - delta / 2.0, positive, delta, value, x, positive + value, true);

					positive += value;
				}
				else
				{
					negative += value;

					Place(item, fill, x - delta / 2.0, negative, delta, -value, x, negative, true);
				}
			}

			if (scale.x)
			{
				Positions.X.Position.Shape(x - delta / 2.0, x + delta / 2.0);
			}

			if (scale.y)
			{
				Positions.Y.Position.Shape(Math.Min(0.0, negative), Math.Max(0.0, positive));
			}

			Close();
		}

		Flush();
	}

	private void Dodge()
	{
		var delta = Delta();

		for (var i = 0; i < bars.Count; i++)
		{
			var bar = bars[i];
			var n = bar.y.Count;

			var w = delta / n;
			var x = bar.x - delta / 2.0;

			for (var j = 0; j < n; j++)
			{
				var (item, fill, value) = bar.y[j];

				Place(item, fill, x, value >= 0 ? 0 : value, w, Math.Abs(value), x + w / 2.0, value, n == 1);

				if (scale.x)
				{
					Positions.X.Position.Shape(x, x + w);
				}

				if (scale.y)
				{
					if (value >= 0)
					{
						Positions.Y.Position.Shape(0, value);
					}
					else
					{
						Positions.Y.Position.Shape(value, 0);
					}
				}

				x += w;
			}

			Close();
		}

		Flush();
	}

	protected override void Set()
	{
		if (adjustment == PositionAdjustment.Stack)
		{
			Stack();
		}
		else if (adjustment == PositionAdjustment.Dodge)
		{
			Dodge();
		}
		else
		{
			throw new NotImplementedException();
		}
	}

	protected override IReadOnlyList<ISeriesIndex> InspectSeries(Inspect<T> inspect)
		=> SeriesIndex<T>.Build(
			inspect,
			Included(),
			InspectAxis.Coordinate(Selectors.X!),
			InspectAxis.HasValue(Selectors.Y!),
			InspectGroup.Of(Aesthetics.Fill),
			item => (Positions.X.Map(item), Positions.Y.Map(item)),
			InspectAxis.Limit<T, TX>(inspect),
			barWidth,
			xPosition is null ? null : item => Positions.X.Map(item),
			xPosition is { } position ? cursor => Mapped(position, cursor) : null);

	private static double Mapped(Scales.Position<TX> position, double cursor)
	{
		try
		{
			return position.Map(InspectAxis.Value<TX>(cursor));
		}
		catch (GGNetUserException)
		{
			return double.NaN;
		}
	}

	public override void Clear()
	{
		base.Clear();

		bars.Clear();
		index.Clear();
		open.Clear();
		current.Clear();
	}
}
