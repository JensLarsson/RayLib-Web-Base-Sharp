using Engine;

namespace RayLibWebBase.Scenes;

/// <summary>
/// What a scene gets each frame: the seconds since the last one, and the pointer samples that came in
/// meanwhile, oldest first. The list is reused, so it is only good for this frame.
/// </summary>
public readonly record struct FrameInput(float Dt, IReadOnlyList<PointerSample> Samples);

/// <summary>
/// One screen of the game. Each frame the game calls <see cref="Update"/>, which reads input and changes
/// the scene's state, then <see cref="Draw"/>, which shows that state and changes nothing.
/// </summary>
public interface IScene
{
    void Update(in FrameInput input);

    void Draw();
}
