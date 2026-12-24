namespace GGNet.Headless.Tests;

// Diffable public-API manifest: the exported types of each assembly, pinned by
// snapshot. A change here is a deliberate surface decision, not an accident.
public class PublicApiTests
{
	private static string Manifest(Assembly assembly)
		=> string.Join('\n', assembly
			.GetExportedTypes()
			.Select(type => type.FullName)
			.OrderBy(name => name, StringComparer.Ordinal));

	[Fact]
	public async Task GGNet()
	{
		// Arrange

		var assembly = typeof(PlotContext).Assembly;

		// Act

		var manifest = Manifest(assembly);

		// Assert

		await Verifier.Verify(manifest, extension: "txt");
	}

	// The view source is a script contract as much as a type: its members are pinned here, not only its name.
	[Fact]
	public void TheViewSourceSurface()
	{
		// Arrange

		var context = typeof(PlotContext<,,>);
		var source = typeof(PlotViewSource);

		// Act

		var members = context.GetMethods().Where(method => method.Name == nameof(PlotContext<int, double, double>.ViewSourceAsync))
			.Concat<MemberInfo>(source.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
			.Select(member => member.ToString())
			.Order(StringComparer.Ordinal);

		// Assert

		members.Should().Equal(
			"Microsoft.JSInterop.IJSObjectReference Reference",
			"Microsoft.JSInterop.IJSObjectReference get_Reference()",
			"System.Threading.Tasks.ValueTask DisposeAsync()",
			"System.Threading.Tasks.ValueTask`1[GGNet.PlotViewSource] ViewSourceAsync(Microsoft.JSInterop.IJSRuntime, System.Threading.CancellationToken)",
			"Void .ctor(Microsoft.JSInterop.IJSObjectReference)");
	}

	[Fact]
	public async Task Headless()
	{
		// Arrange

		var assembly = typeof(Host).Assembly;

		// Act

		var manifest = Manifest(assembly);

		// Assert

		await Verifier.Verify(manifest, extension: "txt");
	}
}
