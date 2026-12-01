using System.Collections.Concurrent;

namespace Engine;

/// <summary>
/// Where async code carries on. The hosts install this on the game's thread and run what it has gathered at the start
/// of every frame, before the game's own. So after an <c>await</c> (a web request, say), game code resumes on the game's
/// thread, in step with the frames, and nothing changes the game's state halfway through one. On the desktop what is
/// awaited runs on other threads; in the browser there is only the one.
/// <para>
/// Never wait for a task with <c>.Result</c> or <c>.Wait()</c> before it has finished: on the game's thread, the code
/// it waits for would itself be waiting for the next frame. Check <c>IsCompleted</c> each frame instead, or await it.
/// </para>
/// </summary>
internal sealed class FrameSynchronizationContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _posted = new();

    public override void Post(SendOrPostCallback callback, object? state) => _posted.Enqueue((callback, state));

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Runs what was posted before this call. What that posts in turn waits for the next frame.</summary>
    public void Run()
    {
        for (int n = _posted.Count; n > 0 && _posted.TryDequeue(out var posted); n--) posted.Callback(posted.State);
    }

    /// <summary>Installs a new one on the calling thread, the game's.</summary>
    public static FrameSynchronizationContext Install()
    {
        var context = new FrameSynchronizationContext();
        SetSynchronizationContext(context);
        return context;
    }
}
