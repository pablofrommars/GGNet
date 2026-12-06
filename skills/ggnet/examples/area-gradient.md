# Area chart with a faded fill

- Chart: `area`
- Pinned SVG: [`GalleryTests.AreaGradient.verified.svg`](../../../tests/GGNet.Headless.Tests/Gallery/GalleryTests.AreaGradient.verified.svg)
- When: A trend whose level is far from zero, or crosses it, drawn as a line with a soft fill underneath (a dashboard curve). Use the plain `area` recipe when the magnitude from zero is the message.

```csharp
PlotContext.Build(xy, i => i.X, i => i.Y)
	.Geom_Area(fillOpacity: 0.6, baseline: AreaBaseline.PanelEdge, fillOpacityBottom: 0.0)
	.Geom_Line(strokeWidth: 2)
	.Style()
```
`baseline: AreaBaseline.PanelEdge` runs the fill from the curve to the panel's lower edge and leaves zero out of the y range. `fillOpacityBottom` fades the fill from `fillOpacity` at the top of the panel to that opacity at its bottom; GGNet sizes the gradient to the panel, so there is nothing to measure or define outside the plot.
