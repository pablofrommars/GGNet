using Microsoft.JSInterop;

namespace GGNet.Components.Tests;

// The view source's .NET half: the module is asked for the source of this context's plot, each panel tells the
// module which plot's view it feeds, and disposing the source in .NET ends its subscriptions in the script.
public class PlotViewSourceTests : BunitContext
{
	private const string ModulePath = "./_content/GGNet/Components/Panel.razor.js";

	private sealed record P(double X, double Y);

	private static readonly P[] data =
	[
		new(1.0, 2.0),
		new(2.0, 3.5),
		new(3.0, 2.8)
	];

	private static PlotContext<P, double, double> PointPlot(bool flip = false)
	{
		var context = PlotContext.Build(data, i => i.X, i => i.Y).Geom_Point();
		if (flip)
		{
			context.Flip = true;
		}

		return context.Style();
	}

	private IRenderedComponent<Plot<P, double, double>> Render(PlotContext<P, double, double> context, InteractivityOptions interactivity)
		=> Render<Plot<P, double, double>>(parameters => parameters
			.Add(p => p.Context, context)
			.Add(p => p.RenderMode, RenderMode.InteractiveAuto)
			.Add(p => p.Interactivity, interactivity));

	[Fact]
	public async Task TheModuleIsAskedForTheSourceOfThisContextsPlot()
	{
		// Arrange

		var context = PointPlot();
		var module = JSInterop.SetupModule(ModulePath);
		module.SetupModule(invocation => invocation.Identifier == "viewSource");

		// Act

		var source = await context.ViewSourceAsync(JSInterop.JSRuntime, Xunit.TestContext.Current.CancellationToken);

		// Assert

		using var _ = new AssertionScope();
		source.Should().NotBeNull();
		source!.Reference.Should().NotBeNull();
		module.Invocations.Should().ContainSingle(i => i.Identifier == "viewSource")
			.Which.Arguments.Should().Equal(context.Id);
	}

	[Fact]
	public async Task DisposingTheSourceEndsItsSubscriptionsOnceAndReleasesIt()
	{
		// Arrange

		var context = PointPlot();
		var module = JSInterop.SetupModule(ModulePath);
		var script = module.SetupModule(invocation => invocation.Identifier == "viewSource");
		script.SetupVoid("dispose").SetVoidResult();
		var source = await context.ViewSourceAsync(JSInterop.JSRuntime, Xunit.TestContext.Current.CancellationToken);

		// Act

		await source!.DisposeAsync();
		await source.DisposeAsync();

		// Assert

		script.Invocations.Where(i => i.Identifier == "dispose").Should().ContainSingle();
	}

	[Fact]
	public async Task ADisconnectedCircuitStillReleasesTheSource()
	{
		// Arrange

		var reference = new DisconnectedReference();
		var source = new PlotViewSource(reference);

		// Act

		var dispose = async () => await source.DisposeAsync();

		// Assert

		await dispose.Should().NotThrowAsync();
		reference.Disposals.Should().Be(1);
	}

	[Theory]
	[InlineData(true, false, true)]
	[InlineData(false, true, true)]
	[InlineData(true, false, false)]
	public void EachPanelFeedsItsPlotsViewWhenItsFramesAreStampedOnAHorizontalXAxis(bool pan, bool touch, bool horizontal)
	{
		// Arrange

		var context = PointPlot(flip: !horizontal);
		var module = JSInterop.SetupModule(ModulePath);
		module.SetupVoid("initialize", _ => true).SetVoidResult();
		var interactivity = new InteractivityOptions { Pan = pan, Touch = touch ? new() { Navigation = TouchNavigation.PanAndPinchX } : new() };

		// Act

		var cut = Render(context, interactivity);

		// Assert

		cut.WaitForAssertion(() => module.Invocations.Should().ContainSingle(i => i.Identifier == "initialize"));
		module.Invocations.Single(i => i.Identifier == "initialize").Arguments[^1]
			.Should().BeEquivalentTo(new { View = horizontal ? context.Id : null });
	}

	[Fact]
	public void APlotWhoseFramesAreNotStampedFeedsNoView()
	{
		// Arrange

		var context = PointPlot();
		var module = JSInterop.SetupModule(ModulePath);
		module.SetupVoid("initialize", _ => true).SetVoidResult();

		// Act

		var cut = Render(context, new InteractivityOptions { Zoom = ZoomAxis.X, Touch = new() });

		// Assert

		cut.WaitForAssertion(() => module.Invocations.Should().ContainSingle(i => i.Identifier == "initialize"));
		module.Invocations.Single(i => i.Identifier == "initialize").Arguments[^1]
			.Should().BeEquivalentTo(new { View = (string?)null });
	}

	private sealed class DisconnectedReference : IJSObjectReference
	{
		public int Disposals { get; private set; }

		public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
			=> ValueTask.FromException<TValue>(new JSDisconnectedException("The circuit is gone."));

		public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
			=> ValueTask.FromException<TValue>(new JSDisconnectedException("The circuit is gone."));

		public ValueTask DisposeAsync()
		{
			Disposals++;
			return ValueTask.CompletedTask;
		}
	}
}
