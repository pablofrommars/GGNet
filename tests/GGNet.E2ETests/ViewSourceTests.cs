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

	// How far, in screen px, a cursor placed from the view may stand from the line GGNet drew.
	private const double Placed = 0.5;

	// How far, in px of the plot area, a pinned cursor's value may move while it rides a preview.
	private const double Drift = 0.1;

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

	[Fact]
	public async Task TheCursorIsNullWithNothingInspected()
	{
		// Arrange

		await using var session = await OpenAsync();

		// Act

		var view = await session.CursorViewAsync();

		// Assert

		using var _ = new AssertionScope();
		view.Should().NotBeNull();
		view!.Has.Should().BeTrue("the view carries the field even while it is null");
		view.Cursor.Should().BeNull();
		(await session.TextAsync("cursor")).Should().Be("none");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task AMouseClickPinsACursorThatPlacesOnItsLine()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.CursorPanelPointAsync(0, 0.4);

		// Act

		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		await session.Page.Mouse.ClickAsync((float)x, (float)y);
		await session.WaitForPinnedAsync();
		var placement = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		placement.Cursor.Should().NotBeNull();
		placement.Line.Should().NotBeNull();
		placement.Placed!.Value.Should().BeApproximately(placement.Line!.Value, Placed);
		placement.Line!.Value.Should().BeApproximately(x, 1, "the line stands where the click was");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task ASubscriberIsCalledOnEachMoveOfAHover()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.CursorPanelPointAsync(0, 0.3);
		var during = new List<(Placement placement, int calls)>();
		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		await session.Page.WaitForTimeoutAsync(200);

		// Act

		for (var i = 1; i <= 6; i++)
		{
			await session.Page.Mouse.MoveAsync((float)(x + i * 30), (float)y);
			during.Add((await session.PlacementAsync(), await session.CursorCallsAsync()));
		}

		// Assert

		using var _ = new AssertionScope();
		during.Should().OnlyContain(sample => sample.placement.Cursor != null && sample.placement.Line != null);
		during.Select(sample => sample.placement.Cursor).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each move of the hover moves the cursor to the right");
		during.Select(sample => sample.calls).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each move is a call");
		during.Should().OnlyContain(sample => Math.Abs(sample.placement.Placed!.Value - sample.placement.Line!.Value) <= Placed, "the cursor places on the line under the pointer");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task AHoldScrubAndReleaseIsCalledOnEachMoveAndPinsACursorThatPlacesOnItsLine()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.CursorPanelPointAsync(0, 0.3);
		var during = new List<(Placement placement, int calls)>();

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(x, y));
		await session.Page.WaitForTimeoutAsync(450);
		for (var i = 1; i <= 6; i++)
		{
			await TouchAsync(session.Cdp, "touchMove", Point(x + i * 25, y));
			await session.Page.WaitForTimeoutAsync(30);
			during.Add((await session.PlacementAsync(), await session.CursorCallsAsync()));
		}
		await TouchAsync(session.Cdp, "touchEnd");
		await session.WaitForPinnedAsync();
		var after = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		during.Should().OnlyContain(sample => sample.placement.Cursor != null && sample.placement.Line != null);
		during.Select(sample => sample.placement.Cursor).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each move of the scrub moves the cursor to the right");
		during.Select(sample => sample.calls).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("each move is a call");
		during.Should().OnlyContain(sample => Math.Abs(sample.placement.Placed!.Value - sample.placement.Line!.Value) <= Placed, "the cursor places on the provisional line");
		after.Placed!.Value.Should().BeApproximately(after.Line!.Value, Placed);
		after.Line!.Value.Should().BeApproximately(x + 150, 1, "the pin stands where the finger lifted");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task APinnedCursorStaysThroughAPanPreviewAndPlacesOnItsLine()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (pinX, y) = await session.CursorPanelPointAsync(0, 0.3);
		await session.Page.Mouse.ClickAsync((float)pinX, (float)y);
		await session.WaitForPinnedAsync();
		var pinned = await session.PlacementAsync();
		var (x, _) = await session.CursorPanelPointAsync(0, 0.6);
		var during = new List<Placement>();

		// Act

		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		await session.Page.Mouse.DownAsync();
		for (var i = 1; i <= 6; i++)
		{
			await session.Page.Mouse.MoveAsync((float)(x + i * 25), (float)y);
			if (i > 1)
			{
				during.Add(await session.PlacementAsync());
			}
		}
		await session.Page.Mouse.UpAsync();
		await session.WaitForCursorSettledAsync();
		var after = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		during.Should().OnlyContain(sample => sample.Preview, "every frame of the drag is a preview");
		during.Select(sample => sample.Min).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems("a drag to the right shows earlier times");
		during.Should().OnlyContain(sample => sample.Cursor != null && Math.Abs(sample.Cursor.Value - pinned.Cursor!.Value) / (sample.Max - sample.Min) * sample.AreaWidth <= Drift, "the pin is a data value");
		during.Should().OnlyContain(sample => sample.Line != null && Math.Abs(sample.Placed!.Value - sample.Line.Value) <= Placed, "the cursor places on the line riding the preview");
		during[^1].Line!.Value.Should().BeApproximately(pinned.Line!.Value + 150, 1);
		after.Preview.Should().BeFalse();
		after.Cursor!.Value.Should().BeApproximately(pinned.Cursor!.Value, (after.Max - after.Min) / after.AreaWidth * Drift);
		after.Placed!.Value.Should().BeApproximately(after.Line!.Value, Placed);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task APinnedCursorStaysThroughAPinchPreviewAndPlacesOnItsLine()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (pinX, y) = await session.CursorPanelPointAsync(0, 0.5);
		await TapAsync(session.Page, session.Cdp, pinX, y);
		await session.WaitForPinnedAsync();
		var pinned = await session.PlacementAsync();
		var (x, _) = await session.CursorPanelPointAsync(0, 0.3);
		var during = new List<Placement>();
		const double start = 40;
		const double end = 80;

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(x - start, y), Point(x + start, y, 2));
		for (var i = 1; i <= 6; i++)
		{
			var half = start + (end - start) * i / 6;
			await TouchAsync(session.Cdp, "touchMove", Point(x - half, y), Point(x + half, y, 2));
			await session.Page.WaitForTimeoutAsync(30);
			during.Add(await session.PlacementAsync());
		}
		await TouchAsync(session.Cdp, "touchEnd");
		await session.WaitForCursorSettledAsync();
		var after = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		during.Should().OnlyContain(sample => sample.Preview, "every frame of the pinch is a preview");
		during.Select(sample => sample.Max - sample.Min).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems("spreading the fingers narrows the range");
		during.Should().OnlyContain(sample => sample.Cursor != null && Math.Abs(sample.Cursor.Value - pinned.Cursor!.Value) / (sample.Max - sample.Min) * sample.AreaWidth <= Drift, "the pin is a data value");
		during.Should().OnlyContain(sample => sample.Line != null && Math.Abs(sample.Placed!.Value - sample.Line.Value) <= Placed, "the cursor places on the line riding the preview");
		during[^1].Line!.Value.Should().BeGreaterThan(pinned.Line!.Value + 20, "a pinch about a point left of the pin moves it to the right");
		after.Preview.Should().BeFalse();
		after.Cursor!.Value.Should().BeApproximately(pinned.Cursor!.Value, (after.Max - after.Min) / after.AreaWidth * Drift);
		after.Placed!.Value.Should().BeApproximately(after.Line!.Value, Placed);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task APinPannedOutOfTheRangeIsNull()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (pinX, y) = await session.CursorPanelPointAsync(0, 0.3);
		await session.Page.Mouse.ClickAsync((float)pinX, (float)y);
		await session.WaitForPinnedAsync();
		var pinned = await session.PlacementAsync();
		var (from, _) = await session.CursorPanelPointAsync(0, 0.1);
		var (to, _) = await session.CursorPanelPointAsync(0, 0.9);

		// Act

		await session.Page.Mouse.MoveAsync((float)from, (float)y);
		await session.Page.Mouse.DownAsync();
		await session.Page.Mouse.MoveAsync((float)to, (float)y, new() { Steps = 8 });
		var dragging = await session.PlacementAsync();
		await session.Page.Mouse.UpAsync();
		await session.WaitForCursorSettledAsync();
		var after = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		pinned.Cursor.Should().NotBeNull();
		dragging.Preview.Should().BeTrue();
		dragging.Cursor.Should().BeNull("the pinned line rides out of the plot area and is hidden");
		dragging.Line.Should().BeNull();
		after.Cursor.Should().BeNull("outside the range the line is hidden, never clamped");
		after.Line.Should().BeNull();
		(await session.TextAsync("cursor")).Should().Be("none");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task EscapeMakesTheCursorNull()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.CursorPanelPointAsync(0, 0.4);
		await session.Page.Mouse.ClickAsync((float)x, (float)y);
		await session.WaitForPinnedAsync();
		var pinned = await session.PlacementAsync();

		// Act

		await session.Page.Keyboard.PressAsync("Escape");
		await session.Page.WaitForFunctionAsync("() => document.querySelector('[data-qa=cursor-view]').view?.cursor === null", null, new() { Timeout = 5000 });
		var cleared = await session.PlacementAsync();

		// Assert

		using var _ = new AssertionScope();
		pinned.Cursor.Should().NotBeNull();
		cleared.Cursor.Should().BeNull();
		cleared.Line.Should().BeNull();
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task NoCursorArrivesOnceTheSubscriptionHasEnded()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.CursorPanelPointAsync(0, 0.4);
		await session.Page.Mouse.ClickAsync((float)x, (float)y);
		await session.WaitForPinnedAsync();
		var pinned = await session.TextAsync("cursor");

		// Act

		await session.Page.Locator("[data-qa=cursor-stop]").ClickAsync();
		await session.Page.WaitForTimeoutAsync(300);
		var calls = await session.CursorCallsAsync();
		var cursor = await session.TextAsync("cursor");
		var (other, _) = await session.CursorPanelPointAsync(0, 0.6);
		await session.Page.Mouse.ClickAsync((float)other, (float)y);
		await session.WaitForPinnedAsync();
		var moved = await session.Page.EvaluateAsync<double>("() => document.querySelector('[data-qa=cursor-plot] g[data-ggnet-cursor] line').getBoundingClientRect().left");

		// Assert

		using var _ = new AssertionScope();
		pinned.Should().NotBe("none");
		moved.Should().BeApproximately(other, 1, "the pin moved after the subscription ended");
		(await session.CursorCallsAsync()).Should().Be(calls);
		(await session.TextAsync("cursor")).Should().Be(cursor);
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
		await page.WaitForFunctionAsync("() => document.querySelector('[data-qa=cursor-view]')?.view?.areas.length === 2");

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

	private sealed record CursorView
	{
		public bool Has { get; init; }

		public double? Cursor { get; init; }
	}

	// The cursor placed from the view, as a host's script places it, beside the first shown crosshair line of the plot,
	// measured on screen: the test's own measure of where GGNet drew it.
	private sealed record Placement
	{
		public double Min { get; init; }

		public double Max { get; init; }

		public bool Preview { get; init; }

		public double AreaWidth { get; init; }

		public double? Cursor { get; init; }

		public double? Placed { get; init; }

		public double? Line { get; init; }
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

		public async Task<int> CursorCallsAsync() => int.Parse(await TextAsync("cursor-calls"), CultureInfo.InvariantCulture);

		public Task<CursorView?> CursorViewAsync() => Page.EvaluateAsync<CursorView?>("""
			() => {
			    const view = document.querySelector('[data-qa=cursor-view]').view;
			    return view ? { has: 'cursor' in view, cursor: view.cursor ?? null } : null;
			}
			""");

		public Task<Placement> PlacementAsync() => Page.EvaluateAsync<Placement>("""
			() => {
			    const view = document.querySelector('[data-qa=cursor-view]').view;
			    const area = view.areas[0].getBoundingClientRect();
			    const shown = line => line.getClientRects().length > 0 && getComputedStyle(line).visibility !== 'hidden';
			    const line = [...document.querySelectorAll('[data-qa=cursor-plot] g[data-ggnet-cursor] line, [data-qa=cursor-plot] line[data-ggnet-provisional]')]
			        .filter(shown).map(line => line.getBoundingClientRect()).find(box => box.height > 0);
			    const cursor = view.cursor ?? null;
			    return { min: view.x.min, max: view.x.max, preview: view.preview, areaWidth: area.width, cursor,
			        placed: cursor === null ? null : area.left + (cursor - view.x.min) / (view.x.max - view.x.min) * area.width,
			        line: line ? line.left : null };
			}
			""");

		public async Task<(double x, double y)> CursorPanelPointAsync(int panel, double fraction)
		{
			var locator = Page.Locator("[data-qa=cursor-plot] rect.panel").Nth(panel);
			await locator.ScrollIntoViewIfNeededAsync();
			await Page.WaitForTimeoutAsync(200);
			var box = (await locator.BoundingBoxAsync())!;

			return (box.X + box.Width * fraction, box.Y + box.Height / 2);
		}

		public async Task WaitForPinnedAsync()
		{
			await Page.WaitForFunctionAsync("() => document.querySelector('[data-qa=cursor-plot] g[data-ggnet-cursor][data-ggnet-pinned]:not([visibility=hidden])') && !document.querySelector('[data-qa=cursor-plot] [data-ggnet-interaction]')", null, new() { Timeout = 5000 });
			await Page.WaitForTimeoutAsync(300);
		}

		// The cursor plot's committed frame: no preview, no touch feedback, and the view is the range the marks were rendered for.
		public async Task WaitForCursorSettledAsync()
		{
			await Page.WaitForFunctionAsync("""
				() => {
				    const view = document.querySelector('[data-qa=cursor-view]').view;
				    const fields = document.querySelector('[data-qa=cursor-plot] [data-ggnet-marks-frame]')?.dataset.ggnetView?.split(' ');
				    return view && fields && !view.preview && !document.querySelector('[data-qa=cursor-plot] [data-ggnet-interaction]')
				        && Math.abs(view.x.min - Number(fields[3])) < 1 && Math.abs(view.x.max - Number(fields[4])) < 1;
				}
				""", null, new() { Timeout = 5000 });
			await Page.WaitForTimeoutAsync(300);
		}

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
