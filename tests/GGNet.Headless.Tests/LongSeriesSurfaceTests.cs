namespace GGNet.Headless.Tests;

// The exported-type snapshot cannot see a parameter, so the two signatures the long-series work
// changed are written out here in full.
public class LongSeriesSurfaceTests
{
	private static readonly string[] bar =
	[
		"x", "y", "fillBy", "onclick", "onmouseover", "onmouseout", "tooltip",
		"fill", "fillOpacity", "strokeColor", "strokeOpacity", "strokeWidth",
		"position", "width", "animation", "scale", "inherit", "runs", "inspect"
	];

	[Fact]
	public void GeomBarHasFourOverloadsEndingInInheritRunsInspect()
	{
		// Arrange

		string[][] expected =
		[
			["context", "source", .. bar],
			["context", .. bar],
			["panel", "source", .. bar],
			["panel", .. bar],
		];

		// Act

		var overloads = typeof(BuilderExtensions).GetMethods()
			.Where(method => method.Name == "Geom_Bar")
			.Select(method => method.GetParameters().Select(parameter => parameter.Name!).ToArray())
			.OrderBy(names => string.Join(",", names), StringComparer.Ordinal)
			.ToArray();

		// Assert

		overloads.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
	}

	[Fact]
	public void RunsIsABooleanThatIsOffByDefault()
	{
		// Arrange

		// Act

		var runs = typeof(BuilderExtensions).GetMethods()
			.Where(method => method.Name == "Geom_Bar")
			.Select(method => method.GetParameters().Single(parameter => parameter.Name == "runs"))
			.ToList();

		// Assert

		runs.Should().HaveCount(4).And.OnlyContain(parameter => parameter.ParameterType == typeof(bool) && parameter.HasDefaultValue && Equals(parameter.DefaultValue, false));
	}

	[Fact]
	public void ScaleXInstantTakesStartEndFormatterTimezone()
	{
		// Arrange

		// Act

		var method = typeof(BuilderExtensions).GetMethods().Single(candidate => candidate.Name == "Scale_X_Instant");
		var parameters = method.GetParameters();

		// Assert

		using var _ = new AssertionScope();

		parameters.Select(parameter => parameter.Name).Should().Equal("context", "start", "end", "formatter", "timezone");
		parameters[^1].ParameterType.Should().Be<string>();
		parameters[^1].DefaultValue.Should().BeNull();
		parameters.Skip(1).Should().OnlyContain(parameter => parameter.HasDefaultValue);
	}
}
