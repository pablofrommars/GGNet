using static GGNet.E2ETests.Fixtures.TouchInput;

namespace GGNet.E2ETests;

// Two fingers under the crosshair: they pan and pinch the time window of a plot
// with Pan, previewed in every panel and committed once, while the pin keeps
// its time.
public partial class TimeCursorTests
{
	[Fact]
	public async Task TwoFingersPanEveryPanelBeforeReleaseAndCommitOnce()
	{
		// Arrange

		await using var session = await OpenAsync();
		var panel = await session.PanelAsync("cursor", 0);
		var y = panel.Y + panel.Height / 3;
		await TapAsync(session.Page, session.Cdp, panel.X + panel.Width * 0.5, y);
		await session.WaitForTextAsync("pinned", "pinned");
		var time = await session.TextAsync("cursor-time");
		var changes = await session.TextAsync("position-changes");
		var ax = panel.X + panel.Width * 0.45;
		var bx = panel.X + panel.Width * 0.60;
		var travel = panel.Width * 0.2;

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(ax, y), Point(bx, y + 50, 2));
		for (var i = 1; i <= 10; i++)
		{
			await TouchAsync(session.Cdp, "touchMove", Point(ax - i * travel / 10, y), Point(bx - i * travel / 10, y + 50, 2));
			await session.Page.WaitForTimeoutAsync(30);
		}
		var previews = await session.PreviewsAsync("cursor");
		var during = await session.CursorsAsync("cursor");
		var before = await session.TextAsync("view-changes");
		await TouchAsync(session.Cdp, "touchEnd", Point(bx - travel, y + 50, 2));
		await session.WaitForTextAsync("view-changes", "1");
		await session.Page.WaitForTimeoutAsync(600);
		await TouchAsync(session.Cdp, "touchEnd");
		await session.Page.WaitForTimeoutAsync(700);
		var after = await session.CursorsAsync("cursor");

		// Assert

		using var _ = new AssertionScope();
		before.Should().Be("0", "nothing is committed while the fingers are down");
		previews.Should().HaveCount(4).And.OnlyContain(preview => preview.StartsWith("translate(-", StringComparison.Ordinal));
		previews.Select(Session.Scale).Should().OnlyContain(scale => Math.Abs(scale - 1) < 0.001);
		during.Should().OnlyContain(cursor => cursor.Visible && Math.Abs(cursor.Fraction - 0.3) < 0.003, "the pinned line rides with the marks");
		(await session.TextAsync("view-changes")).Should().Be("1");
		(await session.TextAsync("window")).Should().NotBe("—");
		(await session.PreviewsAsync("cursor")).Should().OnlyContain(preview => preview == string.Empty);
		after.Should().OnlyContain(cursor => cursor.Visible && cursor.Pinned && Math.Abs(cursor.Fraction - 0.3) < 0.003);
		(await session.TextAsync("cursor-time")).Should().Be(time, "the pin is a time, not a place on the screen");
		(await session.TextAsync("position-changes")).Should().Be(changes, "lifting the fingers one after the other selects nothing");
		session.Errors.Should().BeEmpty();
	}

	[Theory]
	[InlineData(2.0)]
	[InlineData(0.8)]
	public async Task APinchZoomsTheTimeWindowAboutTheFingers(double spread)
	{
		// Arrange

		await using var session = await OpenAsync();
		var panel = await session.PanelAsync("cursor", 1);
		var y = panel.Y + panel.Height / 3;
		var middle = panel.X + panel.Width * 0.5;
		await TapAsync(session.Page, session.Cdp, middle, y);
		await session.WaitForTextAsync("pinned", "pinned");
		var time = await session.TextAsync("cursor-time");
		var start = panel.Width * 0.1;
		var end = start * spread;

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(middle - start, y), Point(middle + start, y, 2));
		for (var i = 1; i <= 10; i++)
		{
			var half = start + (end - start) * i / 10;
			await TouchAsync(session.Cdp, "touchMove", Point(middle - half, y), Point(middle + half, y, 2));
			await session.Page.WaitForTimeoutAsync(30);
		}
		var previews = await session.PreviewsAsync("cursor");
		await TouchAsync(session.Cdp, "touchEnd");
		await session.WaitForTextAsync("view-changes", "1");
		await session.Page.WaitForTimeoutAsync(700);
		var minutes = await session.WindowMinutesAsync();
		var cursors = await session.CursorsAsync("cursor");

		// Assert

		using var _ = new AssertionScope();
		previews.Select(Session.Scale).Should().HaveCount(4).And.OnlyContain(scale => Math.Abs(scale - spread) < 0.001);
		minutes.Should().BeApproximately(24 * 60 / spread, 24 * 60 / spread * 0.06, "the window narrows or widens by the spread of the fingers");
		cursors.Should().OnlyContain(cursor => cursor.Visible && cursor.Pinned && Math.Abs(cursor.Fraction - 0.5) < 0.004, "the time under the fingers stays under them");
		(await session.TextAsync("cursor-time")).Should().Be(time);
		(await session.TextAsync("view-changes")).Should().Be("1");
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task TwoFingersThatDoNotMoveCommitNothing()
	{
		// Arrange

		await using var session = await OpenAsync();
		var panel = await session.PanelAsync("cursor", 0);
		var y = panel.Y + panel.Height / 3;

		// Act

		await TouchAsync(session.Cdp, "touchStart", Point(panel.X + panel.Width * 0.4, y), Point(panel.X + panel.Width * 0.6, y, 2));
		await session.Page.WaitForTimeoutAsync(200);
		await TouchAsync(session.Cdp, "touchEnd");
		await session.Page.WaitForTimeoutAsync(900);

		// Assert

		using var _ = new AssertionScope();
		(await session.TextAsync("view-changes")).Should().Be("0");
		(await session.TextAsync("position-changes")).Should().Be("0");
		(await session.PreviewsAsync("cursor")).Should().OnlyContain(preview => preview == string.Empty);
		session.Errors.Should().BeEmpty();
	}

	[Fact]
	public async Task WithPanThePlotAreaTakesTwoFingerGesturesFromThePage()
	{
		// Arrange

		await using var session = await OpenAsync();

		// Act

		var navigating = await session.TouchActionAsync("cursor");

		// Assert

		navigating.Should().Be("none");
	}

	private static async Task<(double min, double max)> StampedWindowAsync(Session session)
	{
		var stamp = (await session.Page.Locator("[data-qa=cursor] [data-ggnet-view]").First.GetAttributeAsync("data-ggnet-view"))!.Split(' ');

		return (double.Parse(stamp[3], System.Globalization.CultureInfo.InvariantCulture), double.Parse(stamp[4], System.Globalization.CultureInfo.InvariantCulture));
	}

	private static Task<IReadOnlyList<string>> XLabelsAsync(Session session)
		=> session.Page.Locator("[data-qa=cursor] text.x-break-label").AllTextContentsAsync();

	[Fact]
	public async Task WheelingOutPastTheRangeOfAnInstantKeepsThePlotDrawnAndResetRestoresItsLabels()
	{
		// Arrange

		await using var session = await OpenAsync();
		var (x, y) = await session.PointAsync("cursor", 0, 0.5);
		var labels = await XLabelsAsync(session);
		// NodaTime's Instant range in Unix milliseconds, and the minutes between its ends; this project does not reference NodaTime.
		const double first = -377_673_580_800_000;
		const double last = 253_402_300_799_999;
		const string clamped = "10517931360";
		await session.Page.Mouse.MoveAsync((float)x, (float)y);
		var window = await StampedWindowAsync(session);
		var unrendered = 0;

		// Act — a notch sent before the last one's frame widens the stale window again, so each waits for its frame.

		for (var notch = 1; notch <= 200 && !(window.min < first && window.max > last); notch++)
		{
			var before = await session.Page.Locator("[data-qa=cursor] [data-ggnet-view]").First.GetAttributeAsync("data-ggnet-view");
			await session.Page.Mouse.WheelAsync(0, 100);
			try
			{
				await session.Page.WaitForFunctionAsync(
					"before => document.querySelector('[data-qa=cursor] [data-ggnet-view]')?.getAttribute('data-ggnet-view') !== before",
					before,
					new() { Timeout = 2000 });
			}
			catch (TimeoutException)
			{
				unrendered++;
			}
			window = await StampedWindowAsync(session);
		}
		await session.Page.WaitForTimeoutAsync(1000);
		var wide = await StampedWindowAsync(session);
		var wideLabels = await XLabelsAsync(session);
		var minutes = await session.TextAsync("window-minutes");
		await session.Page.Locator("[data-qa=reset]").ClickAsync();
		await session.Page.WaitForTimeoutAsync(1000);

		// Assert

		using var _ = new AssertionScope();
		labels.Should().NotBeEmpty();
		unrendered.Should().Be(0, "every notch commits a frame");
		wide.min.Should().BeLessThan(first);
		wide.max.Should().BeGreaterThan(last);
		wideLabels.Should().NotBeEmpty("the frame for the widest window was drawn with its axis");
		minutes.Should().Be(clamped, "the reported window holds Instant.MinValue and Instant.MaxValue");
		(await XLabelsAsync(session)).Should().Equal(labels);
		session.Errors.Should().BeEmpty();
	}
}
