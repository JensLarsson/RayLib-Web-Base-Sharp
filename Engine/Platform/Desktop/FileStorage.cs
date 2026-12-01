namespace Engine;

/// <summary>Desktop storage: one text file per key, in a folder.</summary>
public sealed class FileStorage : IStorage
{
    private readonly string _folder;

    public FileStorage(string folder) => _folder = folder;

    public string? Read(string key)
    {
        string path = PathOf(key);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public void Write(string key, string value)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(PathOf(key), value);
    }

    private string PathOf(string key) => Path.Combine(_folder, key + ".txt");
}
