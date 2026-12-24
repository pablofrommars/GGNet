using GGNet.Components;
using GGNet.Geoms;
using GGNet.Shapes;

namespace GGNet.Scene;

internal static class ShapeComposer
{
	private static readonly ObjectPool<StringBuilder> pool = new DefaultObjectPoolProvider().CreateStringBuilderPool();

	public static List<ScreenPrimitive> Compose(IReadOnlyList<IGeom> geoms, ICoord coord, Zone zone, double margin = 0.0, bool cartesian = true)
	{
		var scene = new List<ScreenPrimitive>();

		for (var g = 0; g < geoms.Count; g++)
		{
			var geom = geoms[g];

			for (var l = 0; l < geom.Layer.Count; l++)
			{
				var shape = geom.Layer[l];

				_ = shape switch
				{
					Circle circle => ComposeCircle(scene, coord, circle, circle),
					Line line => ComposeLine(scene, coord, line, line),
					Rectangle rectangle => ComposeRectangle(scene, coord, rectangle, rectangle),
					Shapes.Area area => ComposeArea(scene, coord, zone, area, cartesian && geom.Thinned, margin, cartesian),
					Shapes.Path path => ComposePath(scene, coord, path, cartesian && geom.Thinned, zone.X - margin, zone.X + zone.Width + margin),
					Polygon polygon => ComposePolygon(scene, coord, polygon, polygon),
					MultiPolygon multi => ComposeMultiPolygon(scene, coord, multi, multi),
					Text text => ComposeText(scene, coord, text),
					VLine vline => ComposeVLine(scene, coord, zone, vline),
					HLine hline => ComposeHLine(scene, coord, zone, hline),
					ABLine abline => ComposeABLine(scene, coord, zone, abline)
				};
			}
		}

		return scene;
	}

	private static bool ComposeCircle(List<ScreenPrimitive> scene, ICoord coord, IShape shape, Circle circle)
	{
		var (px, py) = coord.Project(circle.X, circle.Y);

		scene.Add(new ScreenCircle(
			shape.Css,
			px,
			py,
			circle.Aesthetic.Radius,
			circle.Aesthetic.Fill,
			circle.Aesthetic.StrokeOpacity,
			circle.Aesthetic.FillOpacity,
			shape.OnClickHandler,
			shape.OnMouseOverHandler,
			shape.OnMouseOutHandler));

		return true;
	}

	private static bool ComposeLine(List<ScreenPrimitive> scene, ICoord coord, IShape shape, Line line)
	{
		var (px1, py1) = coord.Project(line.X1, line.Y1);
		var (px2, py2) = coord.Project(line.X2, line.Y2);

		scene.Add(new ScreenLine(
			shape.Css,
			px1,
			py1,
			px2,
			py2,
			line.Aesthetic.StrokeWidth,
			line.Aesthetic.Stroke,
			line.Aesthetic.StrokeOpacity,
			line.Aesthetic.LineType,
			shape.OnClickHandler,
			shape.OnMouseOverHandler,
			shape.OnMouseOutHandler));

		return true;
	}

	private static bool ComposeRectangle(List<ScreenPrimitive> scene, ICoord coord, IShape shape, Rectangle rectangle)
	{
		var x = coord.ToX(rectangle.X);
		var y = coord.ToY(rectangle.Y + rectangle.Height);
		var width = coord.ToX(rectangle.X + rectangle.Width) - x;
		var height = coord.ToY(rectangle.Y) - y;

		scene.Add(new ScreenRect(
			shape.Css,
			x,
			y,
			width,
			height,
			rectangle.Aesthetic.Fill,
			rectangle.Aesthetic.FillOpacity,
			rectangle.Aesthetic.Stroke,
			rectangle.Aesthetic.StrokeOpacity,
			rectangle.Aesthetic.StrokeWidth,
			shape.OnClickHandler,
			shape.OnMouseOverHandler,
			shape.OnMouseOutHandler));

		return true;
	}

	private static double PanelEdge(ICoord coord, Zone zone, double margin, bool cartesian)
	{
		var (min, max) = coord.YRange;

		return cartesian && margin > 0.0 && zone.Width > 0.0
			? min - (max - min) * margin / zone.Width
			: min;
	}

	private static bool ComposeArea(List<ScreenPrimitive> scene, ICoord coord, Zone zone, Shapes.Area area, bool thin, double margin, bool cartesian)
	{
		if (area.Points.Count == 0)
		{
			return true;
		}

		var left = zone.X - margin;
		var right = zone.X + zone.Width + margin;
		var edge = area.PanelEdge ? PanelEdge(coord, zone, margin, cartesian) : 0.0;

		var sb = pool.Get();
		try
		{
			var thinner = new PathThinner(sb, thin, left, right, "M ");

			for (var j = 0; j < area.Points.Count; j++)
			{
				var (x, _, ymax) = area.Points[j];
				var (px, py) = coord.Project(x, ymax);

				thinner.Add(px, py);
			}

			thinner.Flush();

			for (var j = area.Points.Count - 1; j >= 0; j--)
			{
				var (x, ymin, _) = area.Points[j];
				var (px, py) = coord.Project(x, area.PanelEdge ? edge : ymin);

				thinner.Add(px, py);
			}

			thinner.Flush();

			sb.Append(" Z");

			scene.Add(new ScreenFill(sb.ToString(), area.Aesthetic.Fill, area.Aesthetic.FillOpacity, area.FillOpacityBottom, zone.Y, zone.Y + zone.Height));
		}
		finally
		{
			sb.Clear();
			pool.Return(sb);
		}

		return true;
	}

	private static bool ComposePath(List<ScreenPrimitive> scene, ICoord coord, Shapes.Path path, bool thin, double left, double right)
	{
		if (path.Points.Count == 0)
		{
			return true;
		}

		var sb = pool.Get();
		try
		{
			var thinner = new PathThinner(sb, thin, left - path.Aesthetic.StrokeWidth, right + path.Aesthetic.StrokeWidth);

			for (var j = 0; j < path.Points.Count; j++)
			{
				var (x, y) = path.Points[j];

				if (double.IsNaN(y))
				{
					thinner.Lift();
				}
				else
				{
					var (px, py) = coord.Project(x, y);

					thinner.Add(px, py);
				}
			}

			thinner.Flush();

			scene.Add(new ScreenStroke(
				sb.ToString(),
				path.Aesthetic.StrokeWidth,
				path.Aesthetic.Stroke,
				path.Aesthetic.StrokeOpacity,
				path.Aesthetic.LineType));
		}
		finally
		{
			sb.Clear();
			pool.Return(sb);
		}

		return true;
	}

	private static double SignedArea(ICoord coord, Geospacial.Polygon poly)
	{
		var (fx, fy) = coord.Project(poly.Longitude[0], poly.Latitude[0]);

		var area = 0.0;
		var (px, py) = (fx, fy);

		for (var i = 1; i < poly.Longitude.Length; i++)
		{
			var (cx, cy) = coord.Project(poly.Longitude[i], poly.Latitude[i]);

			area += (px * cy) - (cx * py);

			(px, py) = (cx, cy);
		}

		return area + (px * fy) - (fx * py);
	}

	private static void AppendPolygon(StringBuilder sb, ICoord coord, Geospacial.Polygon poly)
	{
		var n = poly.Longitude.Length;
		var reverse = (SignedArea(coord, poly) < 0.0) != poly.Hole;

		var index = reverse ? n - 1 : 0;

		var (px, py) = coord.Project(poly.Longitude[index], poly.Latitude[index]);

		sb.Append(CultureInfo.InvariantCulture, $"M {px} {py}");

		for (var i = 1; i < n; i++)
		{
			index = reverse ? n - 1 - i : i;

			(px, py) = coord.Project(poly.Longitude[index], poly.Latitude[index]);

			sb.Append(CultureInfo.InvariantCulture, $" L {px} {py}");
		}

		sb.Append(" Z");
	}

	private static bool ComposePolygon(List<ScreenPrimitive> scene, ICoord coord, IShape shape, Polygon polygon)
	{
		var sb = pool.Get();
		try
		{
			AppendPolygon(sb, coord, polygon.Path);

			scene.Add(new ScreenPolygon(
				shape.Css,
				sb.ToString(),
				polygon.Aesthetic.Fill,
				polygon.Aesthetic.FillOpacity,
				polygon.Aesthetic.Stroke,
				polygon.Aesthetic.StrokeWidth,
				shape.OnClickHandler,
				shape.OnMouseOverHandler,
				shape.OnMouseOutHandler));
		}
		finally
		{
			sb.Clear();
			pool.Return(sb);
		}

		return true;
	}

	private static bool ComposeMultiPolygon(List<ScreenPrimitive> scene, ICoord coord, IShape shape, MultiPolygon multi)
	{
		var sb = pool.Get();
		try
		{
			AppendPolygon(sb, coord, multi.Polygons[0]);

			for (var i = 1; i < multi.Polygons.Length; i++)
			{
				sb.Append(' ');

				AppendPolygon(sb, coord, multi.Polygons[i]);
			}

			scene.Add(new ScreenPolygon(
				shape.Css,
				sb.ToString(),
				multi.Aesthetic.Fill,
				multi.Aesthetic.FillOpacity,
				multi.Aesthetic.Stroke,
				multi.Aesthetic.StrokeWidth,
				shape.OnClickHandler,
				shape.OnMouseOverHandler,
				shape.OnMouseOutHandler));
		}
		finally
		{
			sb.Clear();
			pool.Return(sb);
		}

		return true;
	}

	// INVARIANT: SVG's own transform syntax, unitless numbers and angles in degrees. A browser drops the
	// whole attribute when it meets a CSS unit (deg, rad, px), and the label is drawn at the panel's origin.
	private static string LabelTransform(double x, double y, double degrees)
		=> string.Create(CultureInfo.InvariantCulture, $"translate({x}, {y}) rotate({degrees})");

	private static bool ComposeText(List<ScreenPrimitive> scene, ICoord coord, Text text)
	{
		var (px, py) = coord.Project(text.X, text.Y);

		scene.Add(new ScreenText(
			LabelTransform(px, py, text.Aesthetic.Angle),
			text.Aesthetic.Color,
			text.Aesthetic.Anchor.Render(),
			text.Aesthetic.FontSize,
			text.Aesthetic.FontWeight,
			text.Aesthetic.FontStyle,
			text.Value));

		return true;
	}

	private static bool ComposeVLine(List<ScreenPrimitive> scene, ICoord coord, Zone zone, VLine vline)
	{
		var x = coord.ToX(vline.X);

		scene.Add(new ScreenRule(
			x,
			zone.Y,
			x,
			zone.Y + zone.Height,
			vline.Line.StrokeWidth,
			vline.Line.Stroke,
			vline.Line.StrokeOpacity,
			vline.Line.LineType));

		if (string.IsNullOrEmpty(vline.Label))
		{
			return true;
		}

		var offset = 0.025 * zone.Height;

		var y = 0.0;
		var angle = 0.0;

		if (vline.Text.Anchor == Anchor.End)
		{
			x += 3;
			y = zone.Y + offset;
			angle = 90;
		}
		else
		{
			x -= 3;
			y = zone.Y + zone.Height - offset;
			angle = -90;
		}

		scene.Add(new ScreenLabel(
			vline.Text.Color,
			vline.Text.Opacity,
			Anchor.Start.Render(),
			vline.Text.FontSize,
			vline.Text.FontWeight,
			vline.Text.FontStyle,
			LabelTransform(x, y, angle),
			vline.Label));

		return true;
	}

	private static bool ComposeHLine(List<ScreenPrimitive> scene, ICoord coord, Zone zone, HLine hline)
	{
		var y = coord.ToY(hline.Y);

		scene.Add(new ScreenRule(
			zone.X,
			y,
			zone.X + zone.Width,
			y,
			hline.Line.StrokeWidth,
			hline.Line.Stroke,
			hline.Line.StrokeOpacity,
			hline.Line.LineType));

		if (string.IsNullOrEmpty(hline.Label))
		{
			return true;
		}

		var offset = 0.025 * zone.Width;

		var x = 0.0;

		if (hline.Text.Anchor == Anchor.End)
		{
			x = zone.X + zone.Width - offset;
		}
		else
		{
			x = zone.X + offset;
		}

		y -= 3;

		scene.Add(new ScreenLabel(
			hline.Text.Color,
			hline.Text.Opacity,
			hline.Text.Anchor.Render(),
			hline.Text.FontSize,
			hline.Text.FontWeight,
			hline.Text.FontStyle,
			string.Create(CultureInfo.InvariantCulture, $"translate({x}, {y})"),
			hline.Label));

		return true;
	}

	private static bool ComposeABLine(List<ScreenPrimitive> scene, ICoord coord, Zone zone, ABLine abline)
	{
		var ymin = coord.XRange.min;
		var ymax = coord.XRange.max;
		if (abline.Transformation.x)
		{
			ymin = coord.XTransformation.Inverse(ymin);
			ymax = coord.XTransformation.Inverse(ymax);
		}

		ymin = abline.A * ymin + abline.B;
		ymax = abline.A * ymax + abline.B;

		if (abline.Transformation.y)
		{
			ymin = coord.YTransformation.Apply(ymin);
			ymax = coord.YTransformation.Apply(ymax);
		}

		var y1 = coord.ToY(ymin);
		var y2 = coord.ToY(ymax);

		scene.Add(new ScreenRule(
			zone.X,
			y1,
			zone.X + zone.Width,
			y2,
			abline.Line.StrokeWidth,
			abline.Line.Stroke,
			abline.Line.StrokeOpacity,
			abline.Line.LineType));

		if (string.IsNullOrEmpty(abline.Label))
		{
			return true;
		}

		var x = 0.0;
		var y = 0.0;
		var offset = 0.05 * zone.Width;

		var tan = (y1 - y2) / zone.Width;
		var angle = Math.Atan(tan);

		if (abline.Text.Anchor == Anchor.End)
		{
			x = zone.X + zone.Width;
			y = y2;

			if (angle >= 0)
			{
				if (ymax > coord.YRange.max)
				{
					x = coord.YRange.max;

					if (abline.Transformation.y)
					{
						x = coord.YTransformation.Inverse(x);
					}

					x = (x - abline.B) / abline.A;

					if (abline.Transformation.x)
					{
						x = coord.XTransformation.Apply(x);
					}

					x = coord.ToX(x);

					y = zone.Y;
				}
			}
			else
			{
				if (ymax < coord.YRange.min)
				{
					x = coord.YRange.min;

					if (abline.Transformation.y)
					{
						x = coord.YTransformation.Inverse(x);
					}

					x = (x - abline.B) / abline.A;

					if (abline.Transformation.x)
					{
						x = coord.XTransformation.Apply(x);
					}

					x = coord.ToX(x);

					y = zone.Y + zone.Height;
				}
			}

			x -= offset;
			y += offset * tan - 3;
		}
		else
		{
			x = zone.X;
			y = y1;

			if (angle >= 0)
			{
				if (ymin < coord.YRange.min)
				{
					x = coord.YRange.min;

					if (abline.Transformation.y)
					{
						x = coord.YTransformation.Inverse(x);
					}

					x = (x - abline.B) / abline.A;

					if (abline.Transformation.x)
					{
						x = coord.XTransformation.Apply(x);
					}

					x = coord.ToX(x);

					y = zone.Y + zone.Height;
				}
			}
			else
			{
				if (ymin < coord.YRange.max)
				{
					x = coord.YRange.max;

					if (abline.Transformation.y)
					{
						x = coord.YTransformation.Inverse(x);
					}

					x = (x - abline.B) / abline.A;

					if (abline.Transformation.x)
					{
						x = coord.XTransformation.Apply(x);
					}

					x = coord.ToX(x);

					y = zone.Y;
				}
			}

			x += offset;
			y -= offset * tan + 3;
		}

		scene.Add(new ScreenAngledLabel(
			LabelTransform(x, y, -angle * 180.0 / Math.PI),
			abline.Text.Color,
			abline.Text.Opacity,
			abline.Text.Anchor.Render(),
			abline.Text.FontSize,
			abline.Text.FontWeight,
			abline.Text.FontStyle,
			abline.Label));

		return true;
	}
}
