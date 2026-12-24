using Microsoft.JSInterop;

namespace GGNet;

/// <summary>
/// The view source of one plot, from <see cref="PlotContext{T, TX, TY}.ViewSourceAsync"/>: pass <see cref="Reference"/> to your
/// own script, which subscribes to the view there. Disposing it ends every subscription made through it.
/// </summary>
/// <param name="reference">The script object of the source.</param>
public sealed class PlotViewSource(IJSObjectReference reference) : IAsyncDisposable
{
	internal const string DisposeMethod = "dispose";

	private int disposed;

	/// <summary>
	/// The script object to hand to your own script: its <c>subscribe(callback)</c> calls back at once with the view, then on
	/// each gesture preview and each rendered frame, and returns a subscription whose <c>dispose()</c> ends it.
	/// </summary>
	public IJSObjectReference Reference { get; } = reference;

	/// <summary>Ends every subscription made through this source and releases the script object.</summary>
	/// <returns>A task that completes once the script has been told.</returns>
	public async ValueTask DisposeAsync()
	{
		if (Interlocked.Exchange(ref disposed, 1) == 1)
		{
			return;
		}

		try
		{
			await Reference.InvokeVoidAsync(DisposeMethod);
		}
		catch (Exception e) when (e is JSDisconnectedException or ObjectDisposedException or TaskCanceledException)
		{
		}
		finally
		{
			try
			{
				await Reference.DisposeAsync();
			}
			catch (Exception e) when (e is JSDisconnectedException or ObjectDisposedException or TaskCanceledException)
			{
			}
		}
	}
}
