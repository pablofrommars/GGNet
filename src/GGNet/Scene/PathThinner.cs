namespace GGNet.Scene;

internal struct PathThinner(StringBuilder sb, bool enabled, double left, double right, string move = " M ")
{
	private (double px, double py) first;
	private (double px, double py) second;
	private (double px, double py) third;
	private (double px, double py) fourth;
	private (double px, double py) lowest;
	private (double px, double py) highest;
	private (double px, double py) last;

	private int count;
	private int lowestAt;
	private int highestAt;
	private double column;
	private bool drawing;
	private bool preceded;

	public void Add(double px, double py)
	{
		if (!enabled)
		{
			Emit((px, py));
			return;
		}

		var floor = px < left ? double.NegativeInfinity : px > right ? double.PositiveInfinity : Math.Floor(px);

		if (count > 0 && floor != column)
		{
			Flush(more: true);
		}

		column = floor;

		switch (count)
		{
			case 0:
				first = (px, py);
				lowest = (px, py);
				highest = (px, py);
				lowestAt = 0;
				highestAt = 0;
				break;
			case 1:
				second = (px, py);
				break;
			case 2:
				third = (px, py);
				break;
			case 3:
				fourth = (px, py);
				break;
			default:
				break;
		}

		if (py > lowest.py)
		{
			lowest = (px, py);
			lowestAt = count;
		}

		if (py < highest.py)
		{
			highest = (px, py);
			highestAt = count;
		}

		last = (px, py);
		count++;
	}

	public void Lift()
	{
		Flush();

		drawing = false;
	}

	public void Flush(bool more = false)
	{
		if (count > 4 && double.IsInfinity(column))
		{
			if (preceded)
			{
				Emit(first);
			}

			if (more || !preceded)
			{
				Emit(last);
			}
		}
		else if (count > 4)
		{
			Emit(first);

			var (early, earlyAt, late, lateAt) = lowestAt <= highestAt
				? (lowest, lowestAt, highest, highestAt)
				: (highest, highestAt, lowest, lowestAt);

			if (earlyAt > 0 && earlyAt < count - 1)
			{
				Emit(early);
			}

			if (lateAt > earlyAt && lateAt < count - 1)
			{
				Emit(late);
			}

			Emit(last);
		}
		else
		{
			if (count > 0)
			{
				Emit(first);
			}

			if (count > 1)
			{
				Emit(second);
			}

			if (count > 2)
			{
				Emit(third);
			}

			if (count > 3)
			{
				Emit(fourth);
			}
		}

		count = 0;
		preceded = more;
	}

	private void Emit((double px, double py) point)
	{
		sb.Append(CultureInfo.InvariantCulture, $"{(drawing ? " L " : move)}{point.px} {point.py}");

		drawing = true;
	}
}
