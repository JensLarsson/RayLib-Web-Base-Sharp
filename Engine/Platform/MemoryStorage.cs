namespace Engine;

/// <summary>Storage that lasts only as long as the run: for tests, and for runs that must not touch saved data.</summary>
public sealed class MemoryStorage : IStorage
{
    private readonly Dictionary<string, string> _values = new();

    public string? Read(string key) => _values.TryGetValue(key, out var value) ? value : null;

    public void Write(string key, string value) => _values[key] = value;
}
