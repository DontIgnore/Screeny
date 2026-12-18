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

    [Fact]
    public void Requests_again_when_recognition_outlives_the_window()
    {
        var memory = new IdleMemory(() => false, () => { });
        var recognition = new TaskCompletionSource();

        var waiting = memory.RequestAfter(recognition.Task);
        Assert.False(memory.IsPending);

        recognition.SetException(new InvalidOperationException()); // failed recognition releases the screenshot too
        Assert.True(waiting.IsCompletedSuccessfully);
        Assert.True(memory.IsPending);
    }

    [Fact]
    public void Finished_recognition_needs_no_second_request()
    {
        var memory = new IdleMemory(() => false, () => { });
        Assert.True(memory.RequestAfter(Task.CompletedTask).IsCompleted);
        Assert.False(memory.IsPending);
    }
}
