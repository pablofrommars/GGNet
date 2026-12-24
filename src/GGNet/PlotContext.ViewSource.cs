using GGNet.Components;

using Microsoft.JSInterop;

namespace GGNet;

public partial class PlotContext<T, TX, TY>
	where TX : struct
	where TY : struct
{
	/// <summary>
	/// Asks the browser for the view source of the plot this context draws, which follows the x range the plot shows
	/// through gesture previews and rendered frames. It needs an interactive plot whose <c>Interactivity</c> has pan or touch.
	/// </summary>
	/// <param name="runtime">The JS runtime of the circuit that renders the plot.</param>
	/// <param name="token">Cancels the call.</param>
	/// <returns>The view source, or null when the circuit is gone; dispose it to end every subscription made through it.</returns>
	public ValueTask<PlotViewSource?> ViewSourceAsync(IJSRuntime runtime, CancellationToken token = default)
		=> PanelInterop.ViewSourceAsync(runtime, Id, token);
}
