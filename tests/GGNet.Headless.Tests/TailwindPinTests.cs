namespace GGNet.Headless.Tests;

// The demo host's stylesheet is a build output produced by one pinned Tailwind binary. These pin the
// three ways that arrangement can quietly come apart: a second copy of Tailwind arriving through npm,
// the version and the binary hashes moving separately, and a built stylesheet becoming tracked again.
public partial class TailwindPinTests
{
	private static readonly string[] publishedBinaries =
	[
		"tailwindcss-linux-arm64",
		"tailwindcss-linux-arm64-musl",
		"tailwindcss-linux-x64",
		"tailwindcss-linux-x64-musl",
		"tailwindcss-macos-arm64",
		"tailwindcss-macos-x64",
		"tailwindcss-windows-x64.exe",
	];

	[GeneratedRegex(@"[\\/](node_modules|bin|obj)[\\/]", RegexOptions.CultureInvariant)]
	private static partial Regex GeneratedDirectory();

	[GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
	private static partial Regex Sha256();

	[Fact]
	public void NoNpmManifestBringsItsOwnTailwind()
	{
		// Arrange

		var manifests = Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "package.json", SearchOption.AllDirectories)
			.Where(path => !GeneratedDirectory().IsMatch(path))
			.ToList();

		// Act

		var naming = manifests.Where(path => File.ReadAllText(path).Contains("tailwind", StringComparison.OrdinalIgnoreCase)).ToList();

		// Assert

		naming.Should().BeEmpty("the build runs the pinned standalone binary; an npm copy would be a second, unpinned Tailwind");
	}

	[Fact]
	public void TheVersionAndTheHashesMoveTogether()
	{
		// Arrange

		var root = RepoRoot();
		var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
		var targets = XDocument.Load(Path.Combine(root, "build", "Tailwind.targets"));

		// Act

		var declared = props.Descendants("TailwindVersion").Select(element => element.Value).ToList();
		var pinned = targets.Descendants("TailwindPinnedVersion").Single().Value;
		var binaries = targets.Descendants("TailwindBinary")
			.ToDictionary(element => element.Attribute("Include")!.Value, element => element.Attribute("Sha256")!.Value);

		// Assert

		using var _ = new AssertionScope();

		declared.Should().ContainSingle("the Tailwind version is declared once").Which.Should().Be(pinned);
		binaries.Keys.Should().BeEquivalentTo(publishedBinaries);
		binaries.Values.Should().AllSatisfy(hash => hash.Should().MatchRegex(Sha256()));
	}

	[Fact]
	public void EveryBuiltStylesheetIsIgnored()
	{
		// Arrange

		var root = RepoRoot();
		var ignored = File.ReadAllLines(Path.Combine(root, ".gitignore")).Select(line => line.Trim()).ToHashSet(StringComparer.Ordinal);

		// Act

		var outputs = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
			.Select(project => (Project: project, Output: XDocument.Load(project).Descendants("TailwindOutput").SingleOrDefault()?.Value))
			.Where(entry => entry.Output is not null)
			.Select(entry => Path.GetRelativePath(root, Path.Combine(Path.GetDirectoryName(entry.Project)!, entry.Output!)).Replace('\\', '/'))
			.ToList();

		// Assert

		using var _ = new AssertionScope();

		outputs.Should().NotBeEmpty("the demo host declares its stylesheet as a build output");
		outputs.Should().AllSatisfy(output => ignored.Should().Contain(output));
	}

	private static string RepoRoot([CallerFilePath] string path = "")
		=> Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));
}
