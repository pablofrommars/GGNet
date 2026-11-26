namespace GGNet.Scales;

using Common;

using GGNet.Formats;

internal class InstantPosition : Position<Instant>
{
	private static readonly LocalTimePattern timePattern = LocalTimePattern.CreateWithInvariantCulture("HH:mm");
	private static readonly LocalDatePattern datePattern = LocalDatePattern.CreateWithInvariantCulture("MMM d");

	private const int MinutesPerDay = 1440;

	// TODO: calibration — the smallest share of the view a day must occupy to get its date in the tier under the axis; a date seen clipped or colliding at the edge of a chart says it is too small.
	private const double MinDayShare = 0.125;

	private readonly IFormatter<Instant> labelFormatter;
	private readonly bool fixedLabels;

	private readonly DateTimeZone calendar;

	public InstantPosition(Instant? start, Instant? end, IFormatter<Instant>? formatter = null, DateTimeZone? zone = null)
	  : base(null, (0, 0, 0, 0))
	{
		Limits = (start, end);

		calendar = zone ?? (formatter as InstantFormatter)?.Zone ?? DateTimeZone.Utc;

		fixedLabels = formatter is not null;
		labelFormatter = formatter ?? new InstantFormatter("H:mm:ss", calendar.Id);
	}

	public override Guide Guide => Guide.None;

	public override void Commit(bool grid)
	{
		var (start, mappedStart) = (Limits.min, _min) switch
		{
			(null, null) => (Instant.FromUnixTimeSeconds(0), 0),
			(null, double min) => (Instant.FromUnixTimeMilliseconds((long)min), min),
			(Instant limit, _) => (limit, Map(limit)),
		};

		var (end, mappedEnd) = (Limits.max, _max) switch
		{
			(null, null) => (Instant.FromUnixTimeSeconds(0), 0),
			(null, double max) => (Instant.FromUnixTimeMilliseconds((long)max), max),
			(Instant limit, _) => (limit, Map(limit)),
		};

		if (CommitViewRange())
		{
			start = Instant.FromUnixTimeMilliseconds((long)Range.min);
			end = Instant.FromUnixTimeMilliseconds((long)Range.max);
		}
		else
		{
			SetRange(mappedStart, mappedEnd);
		}

		if (!grid)
		{
			return;
		}

		var ladder = CalendarBreaks.Of(start, end, calendar);
		var breaks = ladder?.breaks ?? Wilkinson.Extended(start, end);
		if (breaks is null)
		{
			Titles = [];

			return;
		}

		Breaks = breaks;

		var unit = fixedLabels ? null : ladder?.minutes;
		var labels = new (double, string)[breaks.Length];

		for (var i = 0; i < labels.Length; i++)
		{
			var instant = Instant.FromUnixTimeMilliseconds((long)breaks[i]);

			labels[i] = (breaks[i], unit switch
			{
				null => labelFormatter.Format(instant),
				< MinutesPerDay => timePattern.Format(instant.InZone(calendar).TimeOfDay),
				_ => datePattern.Format(instant.InZone(calendar).Date)
			});
		}

		Labels = labels;
		Titles = unit < MinutesPerDay ? Dates(start, end) : [];
	}

	private List<(double, string)> Dates(Instant start, Instant end)
	{
		var titles = new List<(double, string)>();
		var first = start.InZone(calendar).Date;
		var last = end.InZone(calendar).Date;

		if (first == last)
		{
			return titles;
		}

		var span = (end - start).TotalMilliseconds;
		var date = first;

		while (true)
		{
			var from = Instant.Max(start, CalendarBreaks.StartOfDayOrAfter(calendar, date));
			var to = date == LocalDate.MaxIsoValue ? end : Instant.Min(end, CalendarBreaks.StartOfDayOrAfter(calendar, date.PlusDays(1)));
			var shown = (to - from).TotalMilliseconds;

			if (shown >= MinDayShare * span)
			{
				titles.Add((from.ToUnixTimeMilliseconds() + shown / 2.0, datePattern.Format(date)));
			}

			if (date == last)
			{
				break;
			}

			date = date.PlusDays(1);
		}

		return titles;
	}

	public override double Map(Instant key) => key.ToUnixTimeMilliseconds();

	public override Instant? Unmap(double value) => Instant.FromUnixTimeMilliseconds((long)value);

	public override bool InvertsExactly => true;

	public override string? Label(Instant value) => labelFormatter.Format(value);
}
