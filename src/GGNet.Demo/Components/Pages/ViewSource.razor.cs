using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace GGNet.Demo.Components.Pages;

public partial class ViewSource
{
	[Inject]
	private IJSRuntime JS { get; init; } = default!;

	private readonly RenderMode renderMode = RenderMode.Interactive;

	private readonly InteractivityOptions interactivity = new() { Pan = true, Touch = new() { Navigation = TouchNavigation.PanAndPinchX } };

	private readonly InteractivityOptions cursorInteractivity = new() { Pan = true, Crosshair = true, Touch = new() { Navigation = TouchNavigation.PanAndPinchX, Inspect = true } };

	private PlotContext<TelemetryReading, Instant, double> context = default!;

	private PlotContext<TelemetryReading, Instant, double> cursorContext = default!;

	private int version;

	private ElementReference readout;

	private IJSObjectReference? module;

	private PlotViewSource? source;

	private ElementReference cursorReadout;

	private PlotViewSource? cursorSource;

	protected override void OnInitialized()
	{
		context = PlotContext.Build(Telemetry.Readings, r => r.Ts, r => r.Temperature)
			.Scale_X_Instant()
			.Panel(p => p.Scale_Y_Continuous().Geom_Line(color: "#dc2626").YLab("°C"), height: 0.6)
			.Panel(p => p.Scale_Y_Continuous().Geom_Line(y: r => r.Gravity, color: "#2563eb").YLab("SG"), height: 0.4)
			.Title("Followed by the page's script")
			.Style();

		cursorContext = PlotContext.Build(Telemetry.Readings, r => r.Ts, r => r.Temperature)
			.Scale_X_Instant()
			.Panel(p => p.Scale_Y_Continuous().Geom_Line(color: "#dc2626").YLab("°C"), height: 0.6)
			.Panel(p => p.Scale_Y_Continuous().Geom_Line(y: r => r.Gravity, color: "#2563eb").YLab("SG"), height: 0.4)
			.Title("With a crosshair")
			.Style();
	}

	protected override async Task OnAfterRenderAsync(bool firstRender)
	{
		if (!firstRender)
		{
			return;
		}

		try
		{
			module = await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/ViewSource.razor.js");
			source = await context.ViewSourceAsync(JS);

			if (source is not null)
			{
				await module.InvokeVoidAsync("follow", readout, source.Reference);
			}

			cursorSource = await cursorContext.ViewSourceAsync(JS);

			if (cursorSource is not null)
			{
				await module.InvokeVoidAsync("follow", cursorReadout, cursorSource.Reference);
			}
		}
		catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException)
		{
		}
	}

	private async Task StopAsync()
	{
		try
		{
			if (module is not null)
			{
				await module.InvokeVoidAsync("stop", readout);
			}
		}
		catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException)
		{
		}
	}

	private async Task StopCursorAsync()
	{
		try
		{
			if (module is not null)
			{
				await module.InvokeVoidAsync("stop", cursorReadout);
			}
		}
		catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException)
		{
		}
	}

	private async Task DisposeSourceAsync()
	{
		if (source is not null)
		{
			await source.DisposeAsync();
		}
	}

	public async ValueTask DisposeAsync()
	{
		GC.SuppressFinalize(this);

		await DisposeSourceAsync();

		if (cursorSource is not null)
		{
			await cursorSource.DisposeAsync();
		}

		try
		{
			if (module is not null)
			{
				await module.DisposeAsync();
			}
		}
		catch (Exception e) when (e is JSDisconnectedException or ObjectDisposedException or TaskCanceledException)
		{
		}
	}
}
