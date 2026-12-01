using Engine;

namespace RayLibWebBase;

/// <summary>
/// What the game remembers between runs: how often the ball has been thrown. Kept in the platform's
/// storage, a file on the desktop and localStorage in the browser.
/// </summary>
public sealed class Stats
{
    private const string ThrowsKey = "throws";

    private readonly IStorage _storage;

    private Stats(IStorage storage, int throws)
    {
        _storage = storage;
        Throws = throws;
    }

    public int Throws { get; private set; }

    /// <summary>The throws so far, in words.</summary>
    public string Summary => Throws switch
    {
        0 => "Not thrown yet",
        1 => "Thrown once",
        _ => $"Thrown {Throws} times",
    };

    /// <summary>What <paramref name="storage"/> remembers; nothing saved yet is a first run.</summary>
    public static Stats Load(IStorage storage) =>
        new(storage, int.TryParse(storage.Read(ThrowsKey), out int throws) ? throws : 0);

    public void AddThrow()
    {
        Throws++;
        _storage.Write(ThrowsKey, Throws.ToString());
    }
}
