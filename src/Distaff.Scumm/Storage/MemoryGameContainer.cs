namespace Distaff.Scumm.Storage;

/// <summary>
/// A game's files kept in memory, for a host that receives them as uploads (a browser's picked
/// folder or zip) rather than from a folder on disk. Names are matched without regard to case.
/// </summary>
/// <param name="name">The name the files go by, as a folder's name would.</param>
public sealed class MemoryGameContainer(string name) : IGameContainer
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public string Name { get; } = name;

    /// <summary>Adds a file, or replaces one of the same name; returns the container, to add more.</summary>
    public MemoryGameContainer Add(string fileName, byte[] contents)
    {
        _files[fileName] = contents;
        return this;
    }

    /// <inheritdoc />
    public IEnumerable<string> EnumerateFiles() => _files.Keys;

    /// <inheritdoc />
    public bool Exists(string fileName) => _files.ContainsKey(fileName);

    /// <inheritdoc />
    public long GetLength(string fileName) => Get(fileName).Length;

    /// <inheritdoc />
    public Stream Open(string fileName) => new MemoryStream(Get(fileName), writable: false);

    private byte[] Get(string fileName)
        => _files.TryGetValue(fileName, out var bytes) ? bytes : throw new FileNotFoundException(fileName);
}
