using GGNet.Formats;
using GGNet.Scales;

namespace GGNet.Headless.Tests;

public class InstantViewRangeTests
{
	private static readonly double first = Instant.MinValue.ToUnixTimeMilliseconds();
	private static readonly double last = Instant.MaxValue.ToUnixTimeMilliseconds();
	private static readonly double now = Instant.FromUtc(2026, 11, 5, 12, 0).ToUnixTimeMilliseconds();

	private const double Hour = 3_600_000;
	private const double Day = 24 * Hour;

	private static readonly string[] zones = ["UTC", "Europe/Stockholm", "America/New_York", "Pacific/Kiritimati"];

	public static TheoryData<string, double, double> Views()
	{
		var views = new TheoryData<string, double, double>();

		foreach (var zone in zones)
		{
			views.Add(zone, -1e16, now);
			views.Add(zone, now, 1e16);
			views.Add(zone, -1e19, 1e19);
		}

		return views;
	}

	public static TheoryData<string, double, double> Edges()
	{
		var views = new TheoryData<string, double, double>();

		foreach (var zone in zones)
		{
			foreach (var span in new[] { 2 * Hour, 2 * Day, 30 * Day, 365 * Day })
			{
				views.Add(zone, first - span / 2, first + span / 2);
				views.Add(zone, last - span / 2, last + span / 2);
			}
		}

		return views;
	}

	private static void ShouldBeDrawnInside(InstantPosition sut, double min, double max)
	{
		var breaks = sut.Breaks.ToList();

		sut.Range.Should().Be((min, max));
		breaks.Should().OnlyContain(value => value >= min && value <= max && value >= first && value <= last);
		sut.Labels.Select(label => label.value).Should().Equal(breaks);
		sut.Labels.Should().OnlyContain(label => label.label.Length > 0);
		sut.Titles.Should().OnlyContain(title => title.value >= min && title.value <= max && title.title.Length > 0);
	}

	private static InstantPosition Committed(string zone, double min, double max, IFormatter<Instant>? formatter = null)
	{
		var sut = new InstantPosition(null, null, formatter, DateTimeZoneProviders.Tzdb[zone])
		{
			ViewRange = (min, max)
		};

		sut.Commit(grid: true);

		return sut;
	}

	[Theory]
	[MemberData(nameof(Views))]
	public void AViewBeyondTheRangeKeepsItsRangeAndDrawsOnlyRepresentableBreaks(string zone, double min, double max)
	{
		// Arrange

		// Act

		var sut = Committed(zone, min, max);

		// Assert

		using var _ = new AssertionScope();

		sut.Breaks.Should().NotBeEmpty();
		ShouldBeDrawnInside(sut, min, max);
	}

	[Theory]
	[MemberData(nameof(Edges))]
	public void AViewAcrossAnEdgeOfTheRangeDrawsOnlyRepresentableBreaks(string zone, double min, double max)
	{
		// Arrange

		// Act

		var sut = Committed(zone, min, max);

		// Assert

		using var _ = new AssertionScope();

		ShouldBeDrawnInside(sut, min, max);
	}

	[Theory]
	[InlineData(-1e19, -1e18)]
	[InlineData(3e14, 1e19)]
	public void AViewWhollyBeyondTheRangeDrawsNoBreaks(double min, double max)
	{
		// Arrange

		// Act

		var sut = Committed("Europe/Stockholm", min, max);

		// Assert

		using var _ = new AssertionScope();

		sut.Range.Should().Be((min, max));
		sut.Breaks.Should().BeEmpty();
		sut.Labels.Should().BeEmpty();
		sut.Titles.Should().BeEmpty();
	}

	public static TheoryData<string, string, double, double> Formatted() => new()
	{
		{ "America/New_York", "Pacific/Kiritimati", -1e19, 1e19 },
		{ "UTC", "America/New_York", first - Hour, first + 6 * Hour },
		{ "America/New_York", "Pacific/Kiritimati", last - 2 * Hour, last + Hour },
	};

	[Theory]
	[MemberData(nameof(Formatted))]
	public void AFixedFormatterInAnotherZoneLabelsOnlyWhatItsZoneCanShow(string calendar, string labels, double min, double max)
	{
		// Arrange — near an edge the formatter's zone runs out of local time before the calendar's does.

		var formatter = new InstantFormatter("yyyy-MM-dd HH:mm", labels);

		// Act

		var sut = new InstantPosition(null, null, formatter, DateTimeZoneProviders.Tzdb[calendar])
		{
			ViewRange = (min, max)
		};
		sut.Commit(grid: true);

		// Assert

		using var _ = new AssertionScope();

		ShouldBeDrawnInside(sut, min, max);
	}

	[Theory]
	[InlineData(-1e19)]
	[InlineData(-377_673_580_800_001.0)]
	[InlineData(253_402_300_800_000.0)]
	[InlineData(1e19)]
	[InlineData(double.NaN)]
	public void UnmapIsNullOutsideTheRange(double value)
	{
		// Arrange

		var sut = new InstantPosition(null, null);

		// Act

		var key = sut.Unmap(value);

		// Assert

		key.Should().BeNull();
	}

	[Theory]
	[InlineData(-377_673_580_800_000L)]
	[InlineData(0L)]
	[InlineData(1_794_052_800_000L)]
	[InlineData(253_402_300_799_999L)]
	public void UnmapIsExactInsideTheRange(long milliseconds)
	{
		// Arrange

		var sut = new InstantPosition(null, null);

		// Act

		var key = sut.Unmap(milliseconds);

		// Assert

		key.Should().Be(Instant.FromUnixTimeMilliseconds(milliseconds));
	}
}
