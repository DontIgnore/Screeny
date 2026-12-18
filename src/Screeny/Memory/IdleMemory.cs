using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Screeny.Memory;

/// <summary>
/// Returns memory to Windows once the app is idle in the tray: after startup and after a screenshot window closes. The
/// frozen screen and its native WPF bitmaps and textures are freed only by garbage collection, and an idle app allocates
/// nothing, so without this they stay for hours. The video driver keeps its own buffers even then, so unused pages are
/// handed back to Windows as well. Runs after a pause, not on close: repeated screenshots don't pay for it.
/// </summary>
public sealed class IdleMemory
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(3);

    private readonly Func<bool> _isBusy;
    private readonly Action _collect;
    private readonly DispatcherTimer _timer;
    private volatile bool _stopped;

    /// <param name="isBusy">Screenshot in progress or being saved, or the user works in a window: collection is postponed.</param>
    /// <param name="collect">Replaced in tests.</param>
    public IdleMemory(Func<bool> isBusy, Action? collect = null, TimeSpan? delay = null)
    {
        _isBusy = isBusy;
        _collect = collect ?? (() => Task.Run(Collect));
        _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = delay ?? DefaultDelay };
        _timer.Tick += (_, _) => OnTick();
    }

    public bool IsPending => _timer.IsEnabled;

    /// <summary>Startup finished or a heavy window closed. Repeated calls restart the pause.</summary>
    public void Request()
    {
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>Work started again (new screenshot, exit): drops the pending request and the rest of a running collection.</summary>
    public void Stop()
    {
        _stopped = true;
        _timer.Stop();
    }

    /// <summary>
    /// The window closed, but its recognition still runs and holds the screenshot: collect again once it ends.
    /// Call from the UI thread.
    /// </summary>
    public async Task RequestAfter(Task work)
    {
        if (work.IsCompleted) return;
        await work.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        Request();
    }

    public void OnTick()
    {
        if (_isBusy()) return; // timer keeps running: next attempt after the same pause
        _timer.Stop();
        _stopped = false;
        _collect();
    }

    private void Collect()
    {
        // First pass finds unreachable bitmaps, their finalizers free native memory, second pass removes the objects.
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        if (_stopped) return;
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        if (_stopped) return;
        // Pages still needed come back on first touch. Best effort: on failure memory just stays as it is.
        EmptyWorkingSet(CurrentProcess);
    }

    private static readonly IntPtr CurrentProcess = new(-1); // pseudo-handle, needs no closing

    [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr process);
}
