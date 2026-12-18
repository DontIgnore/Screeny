using Screeny.Memory;

namespace Screeny.Tests.Memory;

public class IdleMemoryTests
{
    [Fact]
    public void Collects_once_after_request()
    {
        int collected = 0;
        var memory = new IdleMemory(() => false, () => collected++);
        memory.Request();
        memory.Request();
        Assert.True(memory.IsPending);
        Assert.Equal(0, collected); // not immediately on close

        memory.OnTick();

        Assert.Equal(1, collected);
        Assert.False(memory.IsPending);
    }

    [Fact]
    public void Waits_while_busy()
    {
        bool busy = true;
        int collected = 0;
        var memory = new IdleMemory(() => busy, () => collected++);
        memory.Request();

        memory.OnTick();
        Assert.Equal(0, collected);
        Assert.True(memory.IsPending);

        busy = false;
        memory.OnTick();
        Assert.Equal(1, collected);
    }

    [Fact]
    public void Stop_cancels_pending_collection()
    {
        var memory = new IdleMemory(() => false, () => { });
        memory.Request();
        memory.Stop();
        Assert.False(memory.IsPending);
    }
}
