using System.Globalization;

using static GGNet.E2ETests.Fixtures.TouchInput;

namespace GGNet.E2ETests;

// The view source demo page in a real browser: the page's own script follows the x range the plot shows,
// through gesture previews, commits, a reset, a re-created plot and the end of its subscription.
public class ViewSourceTests(DemoAppFixture fixture) : IClassFixture<DemoAppFixture>
{
	private const int Settled = 900;

	// A millisecond on an Instant axis is far below a pixel; this allows for float rounding of the range only.
	private const double Tolerance = 1;

	[Fact]
	public async Task ASubscriberIsCalledAtOnceWithTheRenderedRange()
	{
		// Arrange

		await using var session = await OpenAsync();

		// Act

		var view = await session.ViewAsync();
		var rendered = await session.RenderedAsync();

		// Assert

		using var _ = new AssertionScope();
		view.Should().NotBeNull();
		view!.Min.Should().BeApproximately(rendered.Min, Tolerance);
		view.Max.Should().BeApproximately(rendered.Max, Tolerance);
		view.Preview.Should().BeFalse();
		view.Areas.Should().Be(2);
		view.Connected.Should().BeTrue();
		int.Parse(await session.TextAsync("calls"), CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(1);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task AMouseDragIsAPreviewOnEachFrameThenTheCommittedRange()
	{
		// Arrange

		await using var session = await OpenAsync();
		var before = (await session.ViewAsync())!;
		var (x, y) = await session.PanelCentreAsync(0);
		var during = new List<(View view, int calls)>();

		// Act

		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		await session.Page.Mouse.DownAsync();
		for (var i = 1; i <= 6; i++)
		{
			await session.Page.Mouse.MoveAsync((float)(x - i * 30), (float)y);
			if (i > 1)
			{
				during.Add(((await session.ViewAsync())!, await session.CallsAsync()));
			}
		}
		await session.Page.Mouse.UpAsync();
		await session.WaitForSettledViewAsync();
		var after = (await session.ViewAsync())!;
		var rendered = await session.RenderedAsync();

		// Assert

		using var _ = new AssertionScope();
		during.Should().HaveCount(5);
		during.Should().OnlyContain(sample => sample.view.Preview, "every frame of the drag is a preview");
		during.Select(sample => sample.calls).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each preview frame is one call");
		during.Select(sample => sample.view.Min).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("a drag to the left shows later times");
		during[0].view.Min.Should().BeGreaterThan(before.Min);
		after.Preview.Should().BeFalse();
		after.Min.Should().BeApproximately(rendered.Min, Tolerance);
		after.Max.Should().BeApproximately(rendered.Max, Tolerance);
		after.Min.Should().BeApproximately(during[^1].view.Min, Tolerance, "the commit shows what the last preview showed");
		after.Max.Should().BeApproximately(during[^1].view.Max, Tolerance);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task APinchIsAPreviewOnEachFrameThenTheCommittedRange()
	{
		// Arrange

		await using var session = await OpenAsync();
		var before = (await session.ViewAsync())!;
		var (x, y) = await session.PanelCentreAsync(0);
		var during = new List<View>();
		const double start = 60;
		const double end = 120;

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(x - start, y), Point(x + start, y, 2));
		for (var i = 1; i <= 6; i++)
		{
			var half = start + (end - start) * i / 6;
			await TouchAsync(session.Cdp, "touchMove", Point(x - half, y), Point(x + half, y, 2));
			await session.Page.WaitForTimeoutAsync(30);
			during.Add((await session.ViewAsync())!);
		}
		await TouchAsync(session.Cdp, "touchEnd");
		await session.WaitForSettledViewAsync();
		var after = (await session.ViewAsync())!;
		var rendered = await session.RenderedAsync();

		// Assert

		using var _ = new AssertionScope();
		during.Should().OnlyContain(view => view.Preview, "every frame of the pinch is a preview");
		during.Select(view => view.Max - view.Min).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems("spreading the fingers narrows the range");
		(during[^1].Max - during[^1].Min).Should().BeApproximately((before.Max - before.Min) * start / end, (before.Max - before.Min) * 0.05);
		after.Preview.Should().BeFalse();
		after.Min.Should().BeApproximately(rendered.Min, Tolerance);
		after.Max.Should().BeApproximately(rendered.Max, Tolerance);
		after.Min.Should().BeApproximately(during[^1].Min, Tolerance, "the commit shows what the last preview showed");
		after.Max.Should().BeApproximately(during[^1].Max, Tolerance);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task AResetShowsTheWholeRangeAgain()
	{
		// Arrange

		await using var session = await OpenAsync();
		var whole = (await session.ViewAsync())!;
		var (x, y) = await session.PanelCentreAsync(0);
		await session.DragAsync(x, y, -150);
		var panned = (await session.ViewAsync())!;

		// Act

		await session.Page.Mouse.DblClickAsync((float)x, (float)y);
		await session.WaitForViewAsync(view => Math.Abs(view.Min - whole.Min) < Tolerance && !view.Preview);
		var reset = (await session.ViewAsync())!;

		// Assert

		using var _ = new AssertionScope();
		panned.Min.Should().NotBeApproximately(whole.Min, Tolerance);
		reset.Preview.Should().BeFalse();
		reset.Min.Should().BeApproximately(whole.Min, Tolerance);
		reset.Max.Should().BeApproximately(whole.Max, Tolerance);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task TheSubscriptionOutlivesAPlotWhoseElementsWereReplaced()
	{
		// Arrange

		await using var session = await OpenAsync();
		var before = (await session.ViewAsync())!;
		await session.Page.EvaluateAsync("() => { window.replacedAreas = document.querySelector('[data-qa=view]').view.areas; }");

		// Act

		await session.Page.Locator("[data-qa=recreate]").ClickAsync();
		await session.Page.WaitForFunctionAsync("() => window.replacedAreas.every(area => !area.isConnected)");
		await session.WaitForViewAsync(view => view.Connected);
		var replaced = (await session.ViewAsync())!;
		var shared = await session.Page.EvaluateAsync<bool>("() => document.querySelector('[data-qa=view]').view.areas.some(area => window.replacedAreas.includes(area))");
		var (x, y) = await session.PanelCentreAsync(0);
		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		await session.Page.Mouse.DownAsync();
		await session.Page.Mouse.MoveAsync((float)(x - 40), (float)y);
		await session.Page.Mouse.MoveAsync((float)(x - 80), (float)y);
		var dragging = (await session.ViewAsync())!;
		await session.Page.Mouse.UpAsync();
		await session.WaitForSettledViewAsync();

		// Assert

		using var _ = new AssertionScope();
		shared.Should().BeFalse("the view names the new plot areas");
		replaced.Connected.Should().BeTrue();
		replaced.Areas.Should().Be(2);
		replaced.Min.Should().BeApproximately(before.Min, Tolerance);
		replaced.Max.Should().BeApproximately(before.Max, Tolerance);
		dragging.Preview.Should().BeTrue("the new plot's previews reach the same subscription");
		dragging.Min.Should().BeGreaterThan(before.Min);
		session.Errors.Should().BeEmpty();
	}

	[Theory]
	[InlineData("stop")]
	[InlineData("dispose")]
	public async Task NothingArrivesOnceTheSubscriptionHasEnded(string end)
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.PanelCentreAsync(0);

		// Act

		await session.Page.Locator($"[data-qa={end}]").ClickAsync();
		await session.Page.WaitForTimeoutAsync(300);
		var calls = await session.CallsAsync();
		var view = await session.TextAsync("view");
		await session.DragAsync(x, y, -150);
		await session.Page.Locator("[data-qa=recreate]").ClickAsync();
		await session.Page.WaitForTimeoutAsync(Settled);

		// Assert

		using var _ = new AssertionScope();
		(await session.CallsAsync()).Should().Be(calls);
		(await session.TextAsync("view")).Should().Be(view);
		session.Errors.Should().BeEmpty();
	}

	private async Task<Session> OpenAsync()
	{
		Assert.SkipUnless(fixture.Available, fixture.Reason);

		var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1185, Height = 1920 }, HasTouch = true });
		var page = await context.NewPageAsync();
		var session = new Session(context, page, await context.NewCDPSessionAsync(page), fixture.AttachServerOutputOnCircuitError(page));

		page.PageError += (_, error) => session.Errors.Add(error);
		page.Console += (_, message) =>
		{
			if (message.Type == "error")
			{
				session.Errors.Add(message.Text);
			}
		};

		await page.GotoAsync(fixture.BaseUrl + "/view-source", new() { WaitUntil = WaitUntilState.NetworkIdle });
		await page.WaitForFunctionAsync("() => document.querySelector('[data-qa=view]')?.view?.areas.length === 2");

		return session;
	}

	// Playwright fills the result by property, so the record needs a parameterless constructor.
	private sealed record View
	{
		public double Min { get; init; }

		public double Max { get; init; }

		public bool Preview { get; init; }

		public int Areas { get; init; }

		public bool Connected { get; init; }
	}

	private sealed record Range(double Min, double Max);

	private sealed record Session(IBrowserContext Context, IPage Page, ICDPSession Cdp, IAsyncDisposable ServerOutput) : IAsyncDisposable
	{
		public List<string> Errors { get; } = [];

		public Task<View?> ViewAsync() => Page.EvaluateAsync<View?>("""
			() => {
			    const view = document.querySelector('[data-qa=view]').view;
			    return view ? { min: view.x.min, max: view.x.max, preview: view.preview, areas: view.areas.length,
			        connected: view.areas.every(area => area.isConnected) } : null;
			}
			""");

		// What the first panel's marks were rendered for, read from GGNet's frame stamp: the test's own measure.
		public async Task<Range> RenderedAsync()
		{
			var fields = await Page.EvaluateAsync<string[]>("() => document.querySelector('[data-qa=plot] [data-ggnet-marks-frame]').dataset.ggnetView.split(' ')");

			return new(double.Parse(fields[3], CultureInfo.InvariantCulture), double.Parse(fields[4], CultureInfo.InvariantCulture));
		}

		public async Task<int> CallsAsync() => int.Parse(await TextAsync("calls"), CultureInfo.InvariantCulture);

		public Task<string> TextAsync(string name) => Page.Locator($"[data-qa={name}]").InnerTextAsync();

		public async Task<(double x, double y)> PanelCentreAsync(int panel)
		{
			var locator = Page.Locator("[data-qa=plot] rect.panel").Nth(panel);
			await locator.ScrollIntoViewIfNeededAsync();
			await Page.WaitForTimeoutAsync(200);
			var box = (await locator.BoundingBoxAsync())!;

			return (box.X + box.Width / 2, box.Y + box.Height / 2);
		}

		public async Task DragAsync(double x, double y, double dx)
		{
			await Page.Mouse.MoveAsync((float)x, (float)y);
			await Page.Mouse.DownAsync();
			await Page.Mouse.MoveAsync((float)(x + dx), (float)y, new() { Steps = 6 });
			await Page.Mouse.UpAsync();
			await WaitForSettledViewAsync();
		}

		// A committed frame: no preview, and the view is the range the marks were rendered for.
		public async Task WaitForSettledViewAsync()
		{
			await Page.WaitForFunctionAsync("""
				() => {
				    const view = document.querySelector('[data-qa=view]').view;
				    const fields = document.querySelector('[data-qa=plot] [data-ggnet-marks-frame]')?.dataset.ggnetView?.split(' ');
				    return view && fields && !view.preview && Math.abs(view.x.min - Number(fields[3])) < 1 && Math.abs(view.x.max - Number(fields[4])) < 1;
				}
				""", null, new() { Timeout = 5000 });
			await Page.WaitForTimeoutAsync(200);
		}

		public async Task WaitForViewAsync(Func<View, bool> condition)
		{
			for (var i = 0; i < 50; i++)
			{
				if (await ViewAsync() is { } view && condition(view))
				{
					return;
				}

				await Task.Delay(100);
			}
		}

		public async ValueTask DisposeAsync()
		{
			try
			{
				await ServerOutput.DisposeAsync();
			}
			finally
			{
				await Context.DisposeAsync();
			}
		}
	}
}
