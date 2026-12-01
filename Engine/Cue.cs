namespace Engine;

/// <summary>Moments in an animation that something happens at once, such as a sound, as its clock passes a mark.</summary>
public static class Cue
{
    /// <summary>
    /// The clock went from <paramref name="before"/> to <paramref name="now"/> this frame and passed <paramref name="at"/>
    /// on the way: true on that one frame, however long or short the frame was.
    /// </summary>
    public static bool Crossed(float before, float now, float at) => before < at && now >= at;
}
