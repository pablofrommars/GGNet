using GGNet.Formats;
using GGNet.Scales;

namespace GGNet.Headless.Tests;

public class InstantAxisTests
{
	private static readonly DateTimeZone stockholm = DateTimeZoneProviders.Tzdb["Europe/Stockholm"];

	private static Instant Local(int year, int month, int day, int hour = 0, int minute = 0)
		=> stockholm.AtLeniently(new LocalDateTime(year, month, day, hour, minute)).ToInstant();

	private static List<Instant> Breaks(Instant start, Instant end, DateTimeZone? zone = null)
	{
		var sut = new InstantPosition(start, end, null, zone ?? stockholm);

		sut.Commit(grid: true);

		return [.. sut.Breaks.Select(value => Instant.FromUnixTimeMilliseconds((long)value))];
	}

	private static List<LocalDateTime> Clock(IEnumerable<Instant> breaks) => [.. breaks.Select(instant => instant.InZone(stockholm).LocalDateTime)];

	[Theory]
	[InlineData(2, 15)]
	[InlineData(6, 60)]
	[InlineData(48, 360)]
	public void ASubDayLadderUnitPutsBreaksOnTheLocalClock(int hours, int unitMinutes)
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);
		var end = start + Duration.FromHours(hours);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		using var _ = new AssertionScope();

		breaks.Should().HaveCountGreaterThanOrEqualTo(3).And.HaveCountLessThanOrEqualTo(10);
		breaks.Should().OnlyContain(instant => instant >= start && instant <= end);
		Clock(breaks).Should().OnlyContain(local => local.Second == 0 && (local.Hour * 60 + local.Minute) % unitMinutes == 0);
		breaks.Zip(breaks.Skip(1), (a, b) => b - a).Should().OnlyContain(gap => gap == Duration.FromMinutes(unitMinutes));
	}

	[Fact]
	public void ThirtyDaysBreakOnLocalMondays()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);
		var end = start + Duration.FromDays(30);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		Clock(breaks).Should().Equal(
			new LocalDateTime(2026, 11, 9, 0, 0),
			new LocalDateTime(2026, 11, 16, 0, 0),
			new LocalDateTime(2026, 11, 23, 0, 0),
			new LocalDateTime(2026, 11, 30, 0, 0));
	}

	[Theory]
	[InlineData(2026, 10, 21, 9)]
	[InlineData(2027, 3, 24, 9)]
	public void DayBreaksStayOnLocalMidnightAcrossADaylightSavingChange(int year, int month, int day, int days)
	{
		// Arrange

		var first = new LocalDate(year, month, day);
		var start = Local(year, month, day) - Duration.FromHours(5);
		var end = stockholm.AtStartOfDay(first.PlusDays(days - 1)).ToInstant() + Duration.FromHours(5);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		Clock(breaks).Should().Equal(Enumerable.Range(0, days).Select(i => first.PlusDays(i).AtMidnight()));
	}

	[Fact]
	public void HourBreaksOnTheAutumnChangeCoverTheRepeatedHour()
	{
		// Arrange — 2026-10-25 in Stockholm has 02:00 to 03:00 twice.

		var start = Local(2026, 10, 25);
		var end = start + Duration.FromHours(9);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		using var _ = new AssertionScope();

		Clock(breaks).Select(local => local.Hour).Should().Equal(0, 1, 2, 2, 3, 4, 5, 6, 7, 8);
		Clock(breaks).Should().OnlyContain(local => local.Minute == 0);
		breaks.Zip(breaks.Skip(1), (a, b) => b - a).Should().OnlyContain(gap => gap == Duration.FromHours(1));
	}

	[Fact]
	public void HourBreaksOnTheSpringChangeSkipTheMissingHour()
	{
		// Arrange — 2027-03-28 in Stockholm has no 02:00 to 03:00.

		var start = Local(2027, 3, 28);
		var end = start + Duration.FromHours(7);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		using var _ = new AssertionScope();

		Clock(breaks).Select(local => local.Hour).Should().Equal(0, 1, 3, 4, 5, 6, 7, 8);
		breaks.Zip(breaks.Skip(1), (a, b) => b - a).Should().OnlyContain(gap => gap == Duration.FromHours(1));
	}

	[Theory]
	[InlineData(2026, 10, 25, 25)]
	[InlineData(2027, 3, 28, 23)]
	public void ThreeHourBreaksFollowTheLocalClockThroughAChange(int year, int month, int day, int hoursInDay)
	{
		// Arrange

		var start = Local(year, month, day);
		var end = start + Duration.FromHours(hoursInDay) - Duration.FromMinutes(30);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		Clock(breaks).Select(local => (local.Hour, local.Minute)).Should().Equal((0, 0), (3, 0), (6, 0), (9, 0), (12, 0), (15, 0), (18, 0), (21, 0));
	}

	[Theory]
	[InlineData(30)]
	[InlineData(2 * 365 * 86_400)]
	public void ASpanOutsideTheLadderKeepsNumericBreaks(long seconds)
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);
		var end = start + Duration.FromSeconds(seconds);
		var numeric = Wilkinson.Extended(start, end);

		// Act

		var breaks = Breaks(start, end);

		// Assert

		breaks.Select(instant => (double)instant.ToUnixTimeMilliseconds()).Should().Equal(numeric);
	}

	private static (List<string> labels, List<(Instant at, string title)> titles) Text(Instant start, Instant end, IFormatter<Instant>? formatter = null, DateTimeZone? zone = null)
	{
		var sut = new InstantPosition(start, end, formatter, zone ?? stockholm);

		sut.Commit(grid: true);

		return ([.. sut.Labels.Select(label => label.label)], [.. sut.Titles.Select(title => (Instant.FromUnixTimeMilliseconds((long)title.value), title.title))]);
	}

	[Fact]
	public void AViewInsideOneDayLabelsTimesOfDayAndHasNoDateTier()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);

		// Act

		var (labels, titles) = Text(start, start + Duration.FromHours(2));

		// Assert

		using var _ = new AssertionScope();

		labels.Should().Equal("13:15", "13:30", "13:45", "14:00", "14:15", "14:30", "14:45", "15:00");
		titles.Should().BeEmpty();
	}

	[Fact]
	public void AViewOfTwoDaysLabelsTimesOfDayUnderADateForEachDay()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);

		// Act

		var (labels, titles) = Text(start, start + Duration.FromHours(48));

		// Assert — each date sits in the middle of the part of its day that is in view.

		using var _ = new AssertionScope();

		labels.Should().Equal("18:00", "00:00", "06:00", "12:00", "18:00", "00:00", "06:00", "12:00");
		titles.Should().Equal(
			(Local(2026, 11, 5, 18, 33) + Duration.FromSeconds(30), "Nov 5"),
			(Local(2026, 11, 6, 12, 0), "Nov 6"),
			(Local(2026, 11, 7, 6, 33) + Duration.FromSeconds(30), "Nov 7"));
	}

	[Fact]
	public void ASliverOfADayAtTheEdgeGetsNoDate()
	{
		// Arrange — twenty minutes of the 5th, then a whole day and more.

		var start = Local(2026, 11, 5, 23, 40);

		// Act

		var (_, titles) = Text(start, start + Duration.FromHours(40));

		// Assert

		titles.Select(title => title.title).Should().Equal("Nov 6", "Nov 7");
	}

	[Fact]
	public void AViewOfThirtyDaysLabelsDatesAndHasNoDateTier()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);

		// Act

		var (labels, titles) = Text(start, start + Duration.FromDays(30));

		// Assert

		using var _ = new AssertionScope();

		labels.Should().Equal("Nov 9", "Nov 16", "Nov 23", "Nov 30");
		titles.Should().BeEmpty();
	}

	[Theory]
	[InlineData(2)]
	[InlineData(48)]
	[InlineData(30 * 24)]
	public void AnExplicitFormatterLabelsEveryBreakAndAddsNoDateTier(int hours)
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);
		var formatter = new InstantFormatter("yyyy-MM-dd HH:mm", "Europe/Stockholm");

		// Act

		var (labels, titles) = Text(start, start + Duration.FromHours(hours), formatter);

		// Assert

		using var _ = new AssertionScope();

		labels.Should().NotBeEmpty().And.OnlyContain(label => Regex.IsMatch(label, @"^2026-1[12]-\d\d \d\d:\d\d$"));
		titles.Should().BeEmpty();
	}

	[Fact]
	public void NumericBreaksKeepTheSecondsFormatInTheNamedZone()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);

		// Act

		var (labels, titles) = Text(start, start + Duration.FromSeconds(30));

		// Assert

		using var _ = new AssertionScope();

		labels.Should().NotBeEmpty().And.OnlyContain(label => Regex.IsMatch(label, @"^13:07:\d\d$"));
		titles.Should().BeEmpty();
	}

	[Fact]
	public async Task TheDateTierIsDrawnUnderTheAxis()
	{
		// Arrange

		var plot = PlotContext.Build(week, s => s.At, s => s.Value)
			.Scale_X_Instant(start: Local(2026, 11, 5, 13, 7), end: Local(2026, 11, 7, 13, 7), timezone: "Europe/Stockholm")
			.Geom_Line()
			.Style();

		// Act

		var svg = await plot.AsStringAsync();

		// Assert

		Regex.Matches(svg, "class=\"x-break-title\"[^>]*>([^<]*)<").Select(match => match.Groups[1].Value).Should().Equal("Nov 5", "Nov 6", "Nov 7");
	}

	private static (List<LocalDateTime> clock, List<string> titles) In(string zoneId, LocalDateTime from, Duration span)
	{
		var zone = DateTimeZoneProviders.Tzdb[zoneId];
		var start = zone.AtLeniently(from).ToInstant();
		var sut = new InstantPosition(start, start + span, null, zone);

		sut.Commit(grid: true);

		var breaks = sut.Breaks.ToList();

		breaks.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();

		return ([.. breaks.Select(value => Instant.FromUnixTimeMilliseconds((long)value).InZone(zone).LocalDateTime)], [.. sut.Titles.Select(title => title.title)]);
	}

	[Fact]
	public void HourBreaksStayOnTheHourWhenClocksGoBackHalfAnHour()
	{
		// Arrange — Lord Howe Island turns 02:00 back to 01:30 on 2026-04-05.

		// Act

		var (clock, _) = In("Australia/Lord_Howe", new LocalDateTime(2026, 4, 5, 0, 0), Duration.FromHours(7));

		// Assert

		clock.Select(local => (local.Hour, local.Minute)).Should().Equal((0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0));
	}

	[Fact]
	public void HourBreaksStayOnTheHourWhenClocksGoForwardHalfAnHour()
	{
		// Arrange — Lord Howe Island turns 02:00 forward to 02:30 on 2026-10-04.

		// Act

		var (clock, _) = In("Australia/Lord_Howe", new LocalDateTime(2026, 10, 4, 0, 0), Duration.FromHours(7));

		// Assert

		clock.Select(local => (local.Hour, local.Minute)).Should().Equal((0, 0), (1, 0), (3, 0), (4, 0), (5, 0), (6, 0), (7, 0));
	}

	[Fact]
	public void AViewBesideADateThatDoesNotExistStillDraws()
	{
		// Arrange — Samoa skipped 2011-12-30 altogether.

		// Act

		var (clock, titles) = In("Pacific/Apia", new LocalDateTime(2011, 12, 29, 12, 0), Duration.FromHours(2));

		// Assert

		using var _ = new AssertionScope();

		clock.Should().HaveCount(9).And.OnlyContain(local => local.Minute % 15 == 0 && local.Date == new LocalDate(2011, 12, 29));
		titles.Should().BeEmpty();
	}

	[Fact]
	public void AViewAcrossADateThatDoesNotExistSkipsIt()
	{
		// Arrange — noon on the 29th to noon on the 31st is twenty-four hours in Samoa.

		// Act

		var (clock, titles) = In("Pacific/Apia", new LocalDateTime(2011, 12, 29, 12, 0), Duration.FromHours(24));

		// Assert

		using var _ = new AssertionScope();

		clock.Select(local => (local.Day, local.Hour)).Should().Equal((29, 12), (29, 15), (29, 18), (29, 21), (31, 0), (31, 3), (31, 6), (31, 9), (31, 12));
		titles.Should().Equal("Dec 29", "Dec 31");
	}

	[Fact]
	public void DayBreaksPassOverADateThatDoesNotExist()
	{
		// Arrange

		// Act

		var (clock, _) = In("Pacific/Apia", new LocalDateTime(2011, 12, 26, 6, 0), Duration.FromDays(6));

		// Assert

		clock.Should().Equal(
			new LocalDateTime(2011, 12, 27, 0, 0),
			new LocalDateTime(2011, 12, 28, 0, 0),
			new LocalDateTime(2011, 12, 29, 0, 0),
			new LocalDateTime(2011, 12, 31, 0, 0),
			new LocalDateTime(2012, 1, 1, 0, 0),
			new LocalDateTime(2012, 1, 2, 0, 0));
	}

	[Theory]
	[InlineData(12, 2, 9)]
	[InlineData(-18, 40, 7)]
	[InlineData(-150, 160, 7)]
	public void TheLastDateOnTheCalendarStillDraws(int fromHour, int hours, int breaks)
	{
		// Arrange — sub-day, six-hour and day breaks, each ending on 9999-12-31.

		// Act

		var (clock, _) = In("UTC", new LocalDateTime(9999, 12, 31, 0, 0).PlusHours(fromHour), Duration.FromHours(hours));

		// Assert

		clock.Should().HaveCount(breaks);
	}

	[Fact]
	public void AViewThatCollapsesDropsItsDateTier()
	{
		// Arrange

		var start = Local(2026, 11, 5, 13, 7);
		var sut = new InstantPosition(start, start + Duration.FromHours(48), null, stockholm);

		sut.Commit(grid: true);

		var before = sut.Titles.Count();
		var at = (double)start.ToUnixTimeMilliseconds();

		// Act

		sut.ViewRange = (at, at);
		sut.Commit(grid: true);

		// Assert

		using var _ = new AssertionScope();

		before.Should().Be(3);
		sut.Titles.Should().BeEmpty();
	}

	public sealed record Sample(Instant At, double Value);

	private static readonly Sample[] week = [.. Enumerable.Range(0, 7 * 24).Select(hour => new Sample(Instant.FromUtc(2026, 11, 2, 12, 0) + Duration.FromHours(hour), hour))];

	private static List<Instant> Rendered(PlotContext<Sample, Instant, double> context)
	{
		context.Geom_Line().Style();
		context.Render();

		return [.. context.Positions.X.Scales[0].Breaks.Select(value => Instant.FromUnixTimeMilliseconds((long)value))];
	}

	[Fact]
	public void TheTimezoneParameterNamesTheCalendar()
	{
		// Arrange

		var context = PlotContext.Build(week, s => s.At, s => s.Value).Scale_X_Instant(timezone: "Europe/Stockholm");

		// Act

		var breaks = Rendered(context);

		// Assert

		Clock(breaks).Should().NotBeEmpty().And.OnlyContain(local => local.TimeOfDay == LocalTime.Midnight);
	}

	[Fact]
	public void WithoutItTheFormattersZoneIsUsed()
	{
		// Arrange

		var context = PlotContext.Build(week, s => s.At, s => s.Value).Scale_X_Instant(formatter: new InstantFormatter("MMM d", "Europe/Stockholm"));

		// Act

		var breaks = Rendered(context);

		// Assert

		Clock(breaks).Should().NotBeEmpty().And.OnlyContain(local => local.TimeOfDay == LocalTime.Midnight);
	}

	[Fact]
	public void WithNeitherTheCalendarIsUtc()
	{
		// Arrange

		var context = PlotContext.Build(week, s => s.At, s => s.Value).Scale_X_Instant();

		// Act

		var breaks = Rendered(context);

		// Assert

		breaks.Should().NotBeEmpty().And.OnlyContain(instant => instant.InUtc().TimeOfDay == LocalTime.Midnight);
	}

	[Fact]
	public void AnUnknownTimezoneIsRefusedAtTheCall()
	{
		// Arrange

		var context = PlotContext.Build(week, s => s.At, s => s.Value);

		// Act

		var act = () => context.Scale_X_Instant(timezone: "Europe/Atlantis");

		// Assert

		act.Should().Throw<GGNetUserException>().WithMessage("*Europe/Atlantis*");
	}
}
