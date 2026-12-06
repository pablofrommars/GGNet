using GGNet.Exceptions;

namespace GGNet;

/// <summary>
/// Where the fill of a <c>Geom_Area</c> layer ends below its curve. Passed as
/// <c>baseline:</c>; the default value is <see cref="Zero"/>.
/// </summary>
public readonly record struct AreaBaseline
{
	private AreaBaseline(bool panelEdge, double? value)
	{
		IsPanelEdge = panelEdge;
		Value = value;
	}

	internal bool IsPanelEdge { get; }

	internal double? Value { get; }

	/// <summary>Fills between zero and y, and trains the y scale to include zero.</summary>
	public static AreaBaseline Zero => default;

	/// <summary>Fills from y to the panel's lower edge, whatever the y range, and trains the y scale by the data only.</summary>
	public static AreaBaseline PanelEdge => new(true, null);

	/// <summary>Fills between a fixed y value and y, and trains the y scale to include that value.</summary>
	/// <param name="y">The baseline, in y-axis data units. Requires a numeric (<c>double</c>) y axis.</param>
	public static AreaBaseline At(double y)
		=> double.IsFinite(y)
			? new(false, y)
			: throw new GGNetUserException("baseline: a fixed baseline must be a finite y value");
}
