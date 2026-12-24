namespace GGNet.E2ETests;

// The headless goldens compare SVG text, which cannot show whether a browser draws a label:
// a transform the browser rejects, or a clip read in the label's own translated space, still
// serializes as expected. These cases measure the rendered page instead.
public class AnnotationLabelTests(DemoAppFixture fixture) : IClassFixture<DemoAppFixture>
{
	private const string Measure = """
		async ([plot, kind]) => {
		    const colours = { text: '#dc2626', vline: '#7c3aed', hline: '#059669', abline: '#d97706' };
		    const host = document.querySelector(`[data-qa="annotations-${plot}"]`);
		    const label = host.querySelector(`text[fill="${colours[kind]}"]`);
		    let svg = label.ownerSVGElement;
		    while (svg.ownerSVGElement) {
		        svg = svg.ownerSVGElement;
		    }
		    const inverse = svg.getScreenCTM().inverse();
		    const box = element => {
		        const r = element.getBoundingClientRect();
		        const a = new DOMPoint(r.left, r.top).matrixTransform(inverse);
		        const b = new DOMPoint(r.right, r.bottom).matrixTransform(inverse);
		        return [a.x, a.y, b.x, b.y];
		    };
		    const [left, top, right, bottom] = box(label);
		    const reference = kind === 'text'
		        ? host.querySelector('circle[fill="#2563eb"]')
		        : host.querySelector(`line[stroke="${colours[kind]}"]`);
		    const [rl, rt, rr, rb] = box(reference);
		    const [px, py, pr, pb] = box(svg.querySelector('rect.panel'));
		    const previous = label.getAttribute('style');
		    label.style.setProperty('fill', '#ff00fe', 'important');
		    label.style.setProperty('fill-opacity', '1', 'important');
		    try {
		        const clone = svg.cloneNode(true);
		        const view = svg.viewBox.baseVal;
		        clone.setAttribute('width', view.width);
		        clone.setAttribute('height', view.height);
		        const url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(clone)],
		            { type: 'image/svg+xml' }));
		        let painted = 0;
		        try {
		            const image = new Image();
		            image.src = url;
		            await image.decode();
		            const canvas = document.createElement('canvas');
		            canvas.width = view.width;
		            canvas.height = view.height;
		            const context = canvas.getContext('2d');
		            context.drawImage(image, 0, 0);
		            const x0 = Math.max(0, Math.floor(left - 4 - view.x));
		            const y0 = Math.max(0, Math.floor(top - 4 - view.y));
		            const x1 = Math.min(view.width, Math.ceil(right + 4 - view.x));
		            const y1 = Math.min(view.height, Math.ceil(bottom + 4 - view.y));
		            if (x1 > x0 && y1 > y0) {
		                const data = context.getImageData(x0, y0, x1 - x0, y1 - y0).data;
		                for (let i = 0; i < data.length; i += 4) {
		                    if (data[i] > 200 && data[i + 1] < 80 && data[i + 2] > 200 && data[i + 3] > 128) {
		                        painted++;
		                    }
		                }
		            }
		        } finally {
		            URL.revokeObjectURL(url);
		        }
		        return [left, top, right, bottom, (rl + rr) / 2, (rt + rb) / 2, px, py, pr, pb, painted];
		    } finally {
		        if (previous === null) label.removeAttribute('style');
		        else label.setAttribute('style', previous);
		    }
		}
		""";

	[Theory]
	[InlineData("static", "text")]
	[InlineData("static", "vline")]
	[InlineData("static", "hline")]
	[InlineData("static", "abline")]
	[InlineData("interactive", "text")]
	[InlineData("interactive", "vline")]
	[InlineData("interactive", "hline")]
	[InlineData("interactive", "abline")]
	public async Task ALabelIsDrawnWholeWhereItsDataPutsIt(string plot, string kind)
	{
		Assert.SkipUnless(fixture.Available, fixture.Reason);

		// Arrange — every label is in capitals without descenders, so a clip that cuts at the
		// baseline leaves nothing of it painted.

		var page = await fixture.Browser.NewPageAsync(new() { ViewportSize = new() { Width = 1400, Height = 1600 } });

		try
		{
			await page.GotoAsync(fixture.BaseUrl + "/annotations", new() { WaitUntil = WaitUntilState.NetworkIdle });
			await page.Locator($"[data-qa=\"annotations-{plot}\"] rect.panel").First.WaitForAsync();

			// Act

			var m = await page.EvaluateAsync<double[]>(Measure, new object[] { plot, kind });

			// Assert

			var (left, top, right, bottom) = (m[0], m[1], m[2], m[3]);
			var (referenceX, referenceY) = (m[4], m[5]);
			var (panelLeft, panelTop, panelRight, panelBottom) = (m[6], m[7], m[8], m[9]);
			var painted = m[10];

			using var _ = new AssertionScope();

			painted.Should().BeGreaterThan(20, "the {0} label's glyphs must be painted, not clipped away", kind);
			left.Should().BeGreaterThanOrEqualTo(panelLeft - 1, "the {0} label must lie in the plot area", kind);
			top.Should().BeGreaterThanOrEqualTo(panelTop - 1, "the {0} label must lie in the plot area", kind);
			right.Should().BeLessThanOrEqualTo(panelRight + 1, "the {0} label must lie in the plot area", kind);
			bottom.Should().BeLessThanOrEqualTo(panelBottom + 1, "the {0} label must lie in the plot area", kind);

			switch (kind)
			{
				case "text":
					left.Should().BeApproximately(referenceX, 2, "an anchor-start text label starts at its point");
					referenceY.Should().BeInRange(top, bottom, "a text label's baseline is its point's y");
					break;
				case "vline":
					left.Should().BeInRange(referenceX - 2, referenceX + 5, "a vertical line's label stands beside its line");
					top.Should().BeApproximately(panelTop + 0.025 * (panelBottom - panelTop), 2, "an end-anchored vertical line's label starts at the top");
					(bottom - top).Should().BeGreaterThan(right - left, "a vertical line's label runs along the line");
					break;
				case "hline":
					right.Should().BeApproximately(panelRight - 0.025 * (panelRight - panelLeft), 2, "an end-anchored horizontal line's label ends at the right");
					bottom.Should().BeInRange(referenceY - 6, referenceY + 2, "a horizontal line's label sits on its line");
					break;
			}
		}
		finally
		{
			await page.CloseAsync();
		}
	}
}
