namespace GGNet.Scales.Common;

internal static class CalendarBreaks
{
	private const int Hour = 60;
	private const int Day = 24 * Hour;
	private const int Week = 7 * Day;

	private static readonly int[] ladder = [1, 5, 15, Hour, 3 * Hour, 6 * Hour, Day, Week];

	// TODO: calibration — the most intervals a view may hold before the next coarser unit is taken; ten labels fit a 560-pixel axis, and a narrower or wider chart that crowds or starves its axis says otherwise.
	private const int MaxIntervals = 9;

	public static (double[] breaks, int minutes)? Of(Instant start, Instant end, DateTimeZone zone)
	{
		if (end <= start)
		{
			return null;
		}

		var span = (end - start).TotalMinutes;
		var unit = 0;

		for (var i = 0; i < ladder.Length; i++)
		{
			if (Math.Floor(span / ladder[i]) <= MaxIntervals)
			{
				unit = ladder[i];
				break;
			}
		}

		if (unit == 0 || (unit == 1 && span < 2.0))
		{
			return null;
		}

		var breaks = new List<double>();

		if (unit < Day)
		{
			Clock(breaks, start, end, zone, unit);
		}
		else
		{
			Dates(breaks, start, end, zone, unit == Week ? 7 : 1);
		}

		return ([.. breaks], unit);
	}

	public static Instant StartOfDayOrAfter(DateTimeZone zone, LocalDate date)
	{
		var mapping = zone.MapLocal(date.AtMidnight());

		return mapping.Count > 0 ? mapping.First().ToInstant() : mapping.LateInterval.Start;
	}

	private static void Clock(List<double> breaks, Instant start, Instant end, DateTimeZone zone, int unit)
	{
		var step = unit * 60_000.0;
		var last = (double)end.ToUnixTimeMilliseconds();

		foreach (var interval in zone.GetZoneIntervals(start, end))
		{
			var offset = interval.WallOffset.Milliseconds;
			var from = (double)(interval.HasStart && interval.Start > start ? interval.Start : start).ToUnixTimeMilliseconds();
			var to = interval.HasEnd && interval.End < end ? interval.End.ToUnixTimeMilliseconds() : last;

			for (var local = Math.Ceiling((from + offset) / step) * step; local - offset < to; local += step)
			{
				Add(breaks, local - offset);
			}
		}

		if ((last + zone.GetUtcOffset(end).Milliseconds) % step == 0.0)
		{
			Add(breaks, last);
		}
	}

	private static void Dates(List<double> breaks, Instant start, Instant end, DateTimeZone zone, int days)
	{
		var date = start.InZone(zone).Date;

		if (days == 7)
		{
			var back = ((int)date.DayOfWeek + 6) % 7;

			if (Period.DaysBetween(LocalDate.MinIsoValue, date) >= back)
			{
				date = date.PlusDays(-back);
			}
		}

		while (true)
		{
			var instant = StartOfDayOrAfter(zone, date);

			if (instant > end)
			{
				break;
			}

			if (instant >= start && instant.InZone(zone).Date == date)
			{
				Add(breaks, instant.ToUnixTimeMilliseconds());
			}

			if (Period.DaysBetween(date, LocalDate.MaxIsoValue) < days)
			{
				break;
			}

			date = date.PlusDays(days);
		}
	}

	private static void Add(List<double> breaks, double value)
	{
		if (breaks.Count == 0 || value > breaks[^1])
		{
			breaks.Add(value);
		}
	}
}
