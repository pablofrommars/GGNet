using GGNet.Transformations;

using static System.Math;

namespace GGNet.Scales;

internal interface IPosition : IScale
{
	void Shape(double min, double max);

	double Coord(double value);

	double Invert(double coord);
}

internal closed class Position<TKey>(ITransformation<TKey>? transformation, (double minMult, double minAdd, double maxMult, double maxAdd) expand) : Continuous<TKey>(transformation), IPosition
	where TKey : struct
{
	protected readonly (double minMult, double minAdd, double maxMult, double maxAdd) expand = expand;

	public override void Train(TKey key) { }

	public (double min, double max) Range { get; protected set; }

	public virtual ITransformation<double> RangeTransformation { get; } = Transformations.Identity<double>.Instance;

	protected double Endpoint(TKey? limit, double? trained) => limit.HasValue ? Map(limit.Value) : trained ?? 0.0;

	protected void SetRange(double min, double max)
	{
		Range = PositionRange.Expand(min, max, expand);
	}

	protected double? _min;
	protected double? _max;

	public (double min, double max)? ViewRange { get; set; }

	protected bool CommitViewRange()
	{
		if (ViewRange is not { } view)
		{
			return false;
		}

		PositionRange.Validate(view.min, view.max);
		Range = view.min == view.max
			? PositionRange.Expand(view.min, view.max, (0, 0, 0, 0))
			: view.max < view.min ? (view.max, view.min) : view;

		return true;
	}

	public virtual void Shape(double min, double max)
	{
		PositionRange.Validate(min, max);
		_min ??= min;
		_max ??= max;

		_min = Min(_min.Value, min);
		_max = Max(_max.Value, max);
	}

	public virtual double Coord(double value)
	{
		if (Range.min == Range.max)
		{
			return 0;
		}

		return PositionRange.Normalize(value, Range.min, Range.max);
	}

	public double Invert(double coord) => PositionRange.Interpolate(Range.min, Range.max, coord);

	public virtual TKey? Unmap(double value) => null;

	public virtual TKey? UnmapViewBound(double value) => Unmap(value);

	public virtual bool InvertsExactly => false;

	public virtual string? Label(TKey value) => null;

	public override void Clear()
	{
		_min = null;
		_max = null;
	}
}

internal interface IPositionMapping<T>
{
	IPosition Position { get; }

	void Train(T item);

	double Map(T item);
}

internal class PositionMapping<T, TKey>(Func<T, TKey> selector, Position<TKey> position) : IPositionMapping<T>
	where TKey : struct
{
	private readonly Func<T, TKey> selector = selector;
	private readonly Position<TKey> position = position;

	public IPosition Position => position;

	public void Train(T item) => position.Train(selector(item));

	public double Map(T item) => position.Map(selector(item));
}

