using Engine;

namespace RayLibWebBase;

/// <summary>Who is playing: the name typed on the title screen, kept between runs like the stats.</summary>
public sealed class Player
{
    private const string NameKey = "name";

    private readonly IStorage _storage;

    private Player(IStorage storage, string name)
    {
        _storage = storage;
        Name = name;
    }

    /// <summary>Empty until one is typed.</summary>
    public string Name { get; private set; }

    public static Player Load(IStorage storage) => new(storage, storage.Read(NameKey) ?? "");

    /// <summary>Keeps <paramref name="name"/>, without the spaces around it.</summary>
    public void Rename(string name)
    {
        name = name.Trim();
        if (name == Name) return;
        Name = name;
        _storage.Write(NameKey, name);
    }
}
