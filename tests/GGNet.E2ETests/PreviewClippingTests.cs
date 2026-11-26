namespace GGNet.E2ETests;

public class PreviewClippingTests(DemoAppFixture fixture) : IClassFixture<DemoAppFixture>
{
	[Theory]
	[InlineData("left")]
	[InlineData("right")]
	[InlineData("top")]
	[InlineData("bottom")]
	public async Task PreviewCannotPaintOrHitTestBeyondThePanel(string edge)
	{
		Assert.SkipUnless(fixture.Available, fixture.Reason);

		// Arrange

		var page = await fixture.Browser.NewPageAsync(new() { ViewportSize = new() { Width = 1400, Height = 1600 } });

		try
		{
			await page.GotoAsync(fixture.BaseUrl + "/drag-pan", new() { WaitUntil = WaitUntilState.NetworkIdle });
			var target = page.Locator("[data-ggnet-pan]").First;
			await target.WaitForAsync();

			// Apply the same marks-only transform as the gesture module directly:
			// this isolates SVG clipping on both axes from the demo's x-only pan.

			// Act

			var result = await target.EvaluateAsync<bool[]>("""
				async (target, edge) => {
				    let svg = target.ownerSVGElement;
				    while (svg.ownerSVGElement) {
				        svg = svg.ownerSVGElement;
				    }
				    const outer = target.parentElement;
				    const panel = outer.parentElement.querySelector('rect.panel');
				    const mark = target.querySelector('circle');
				    const original = mark.getBoundingClientRect();
				    const center = new DOMPoint(original.x + original.width / 2,
				        original.y + original.height / 2).matrixTransform(svg.getScreenCTM().inverse());
				    const bounds = panel.getBBox();
				    const point = new DOMPoint(
				        edge === 'left' ? bounds.x - 8 : edge === 'right' ? bounds.x + bounds.width + 8 : center.x,
				        edge === 'top' ? bounds.y - 8 : edge === 'bottom' ? bounds.y + bounds.height + 8 : center.y);
				    const clip = outer.getAttribute('clip-path');
				    const previousStyle = mark.getAttribute('style');
				    const previousTransform = target.getAttribute('transform');
				    mark.style.setProperty('fill', '#ff00fe', 'important');
				    mark.style.setProperty('stroke', '#ff00fe', 'important');
				    mark.style.setProperty('fill-opacity', '1', 'important');
				    mark.style.setProperty('pointer-events', 'all', 'important');
				    target.setAttribute('transform', `translate(${point.x - center.x}, ${point.y - center.y})`);
				    const client = point.matrixTransform(svg.getScreenCTM());
				    const hit = () => document.elementsFromPoint(client.x, client.y).includes(mark);
				    const painted = async () => {
				        const clone = svg.cloneNode(true);
				        const view = svg.viewBox.baseVal;
				        clone.setAttribute('width', view.width);
				        clone.setAttribute('height', view.height);
				        const url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(clone)],
				            { type: 'image/svg+xml' }));
				        try {
				            const image = new Image();
				            image.src = url;
				            await image.decode();
				            const canvas = document.createElement('canvas');
				            canvas.width = view.width;
				            canvas.height = view.height;
				            const context = canvas.getContext('2d');
				            context.drawImage(image, 0, 0);
				            const [r, g, b, a] = context.getImageData(Math.floor(point.x - view.x),
				                Math.floor(point.y - view.y), 1, 1).data;
				            return r > 240 && g < 15 && b > 240 && a > 240;
				        } finally {
				            URL.revokeObjectURL(url);
				        }
				    };
				    try {
				        const clippedHit = hit();
				        const clippedPaint = await painted();
				        outer.removeAttribute('clip-path');
				        const unboundedHit = hit();
				        const unboundedPaint = await painted();
				        return [clippedHit, clippedPaint, unboundedHit, unboundedPaint];
				    } finally {
				        if (clip !== null) outer.setAttribute('clip-path', clip);
				        if (previousStyle === null) mark.removeAttribute('style');
				        else mark.setAttribute('style', previousStyle);
				        if (previousTransform === null) target.removeAttribute('transform');
				        else target.setAttribute('transform', previousTransform);
				    }
				}
				""", edge);

			// Assert

			using var _ = new AssertionScope();

			result[0].Should().BeFalse("the preview must not intercept events outside the {0} edge", edge);
			result[1].Should().BeFalse("the preview must not paint outside the {0} edge", edge);
			result[2].Should().BeTrue("removing only the fixed outer clip must reproduce the hit-test defect");
			result[3].Should().BeTrue("removing only the fixed outer clip must reproduce the visible spill");
		}
		finally
		{
			await page.CloseAsync();
		}
	}

	[Fact]
	public async Task APreviewShowsTheLineThatLayBeyondTheEdge()
	{
		Assert.SkipUnless(fixture.Available, fixture.Reason);

		// Arrange — zoom in, so that the line continues beyond both edges of the plot area.

		var page = await fixture.Browser.NewPageAsync(new() { ViewportSize = new() { Width = 1400, Height = 1600 } });

		try
		{
			await page.GotoAsync(fixture.BaseUrl + "/time-cursor", new() { WaitUntil = WaitUntilState.NetworkIdle });
			var target = page.Locator("[data-ggnet-pan]").First;
			await target.WaitForAsync();

			const string reach = """
				target => {
				    const panel = target.parentElement.parentElement.querySelector('rect.panel').getBBox();
				    const line = target.querySelector('path[fill=none]');
				    const xs = [...line.getAttribute('d').matchAll(/[ML] (\S+) \S+/g)].map(match => parseFloat(match[1]));
				    return Math.min(...xs) < panel.x - 100 && Math.max(...xs) > panel.x + panel.width + 100;
				}
				""";
			var box = (await target.BoundingBoxAsync())!;
			await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

			for (var i = 0; i < 6 && !await target.EvaluateAsync<bool>(reach); i++)
			{
				await page.Mouse.WheelAsync(0, -240);
				await page.WaitForTimeoutAsync(400);
			}

			(await target.EvaluateAsync<bool>(reach)).Should().BeTrue("the wheel must have zoomed the chart in");

			// Act — the gesture module's own transform, eighty units to the right, exposes the left edge.

			var painted = await target.EvaluateAsync<int>("""
				async target => {
				    let svg = target.ownerSVGElement;
				    while (svg.ownerSVGElement) {
				        svg = svg.ownerSVGElement;
				    }
				    const panel = target.parentElement.parentElement.querySelector('rect.panel').getBBox();
				    const line = target.querySelector('path[fill=none]');
				    const previousStyle = line.getAttribute('style');
				    line.style.setProperty('stroke', '#ff00fe', 'important');
				    line.style.setProperty('stroke-width', '6', 'important');
				    line.style.setProperty('stroke-opacity', '1', 'important');
				    target.setAttribute('transform', 'translate(80, 0)');
				    try {
				        const clone = svg.cloneNode(true);
				        const view = svg.viewBox.baseVal;
				        clone.setAttribute('width', view.width);
				        clone.setAttribute('height', view.height);
				        const url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(clone)],
				            { type: 'image/svg+xml' }));
				        try {
				            const image = new Image();
				            image.src = url;
				            await image.decode();
				            const canvas = document.createElement('canvas');
				            canvas.width = view.width;
				            canvas.height = view.height;
				            const context = canvas.getContext('2d');
				            context.drawImage(image, 0, 0);
				            const strip = context.getImageData(Math.ceil(panel.x - view.x) + 10, Math.floor(panel.y - view.y),
				                50, Math.floor(panel.height)).data;
				            let count = 0;
				            for (let i = 0; i < strip.length; i += 4) {
				                if (strip[i] > 240 && strip[i + 1] < 15 && strip[i + 2] > 240 && strip[i + 3] > 240) {
				                    count++;
				                }
				            }
				            return count;
				        } finally {
				            URL.revokeObjectURL(url);
				        }
				    } finally {
				        target.removeAttribute('transform');
				        if (previousStyle === null) line.removeAttribute('style');
				        else line.setAttribute('style', previousStyle);
				    }
				}
				""");

			// Assert

			painted.Should().BeGreaterThan(0, "the strip the preview exposes must show the line that was drawn beyond the edge");
		}
		finally
		{
			await page.CloseAsync();
		}
	}
}
