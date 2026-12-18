using System.Windows.Threading;

namespace Screeny.Memory;

/// <summary>
/// Returns memory to Windows once the app is idle in the tray after a screenshot window closes. The frozen screen and its
/// native WPF bitmaps and textures are freed only by garbage collection, and an idle app allocates nothing, so without
/// this they stay for hours. Runs after a pause, not on close: repeated screenshots don't pay for it.
/// </summary>
public sealed class IdleMemory
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(3);

    private readonly Func<bool> _isBusy;
    private readonly Action _collect;
    private readonly DispatcherTimer _timer;

    /// <param name="isBusy">Screenshot in progress or being saved: collection is postponed.</param>
    /// <param name="collect">Replaced in tests.</param>
    public IdleMemory(Func<bool> isBusy, Action? collect = null, TimeSpan? delay = null)
    {
        _isBusy = isBusy;
        _collect = collect ?? (() => Task.Run(Collect));
        _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = delay ?? DefaultDelay };
        _timer.Tick += (_, _) => OnTick();
    }

    public bool IsPending => _timer.IsEnabled;

    /// <summary>A heavy window closed. Repeated calls restart the pause.</summary>
    public void Request()
    {
        _timer.Stop();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void OnTick()
    {
        if (_isBusy()) return; // timer keeps running: next attempt after the same pause
        _timer.Stop();
        _collect();
    }

    private static void Collect()
    {
        // First pass finds unreachable bitmaps, their finalizers free native memory, second pass removes the objects.
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
