using Distaff.Scumm.Sound;
using Distaff.Scumm.Storage;

namespace Distaff.Audio;

/// <summary>
/// Finds a CD track's file among the game's files as ScummVM does: <c>track1</c>, <c>track01</c>,
/// <c>track_1</c> and <c>track_01</c> in turn (<c>fillPotentialTrackNames</c>), each with the
/// extensions it can decode (<c>openStreamFile</c>), names in any case. The files are a game's
/// container (a folder's, or files kept in memory, as a browser has them) or a folder on disk.
/// </summary>
public static class CdTrackFiles
{
    private static readonly (string Extension, Func<Stream, ICdTrack> Open)[] Decoders =
    [
        (".flac", s => new FlacTrack(s)),
        (".fla", s => new FlacTrack(s)),
        (".ogg", s => new VorbisTrack(s)),
    ];

    /// <summary>Opens tracks from a game's files, null for one that is not there.</summary>
    public static Func<int, ICdTrack?> In(IGameContainer files) => track => Open(files, track);

    /// <summary>The name, among a game's files, of the file a track is played from, or null.</summary>
    public static string? Find(IGameContainer files, int track) => Match(files.EnumerateFiles(), track);

    /// <summary>A track opened from a game's files, decoded as its extension says; null when there is none.</summary>
    public static ICdTrack? Open(IGameContainer files, int track)
        => Find(files, track) is { } name ? Decode(name, files.Open(name)) : null;

    /// <summary>Opens tracks from <paramref name="folder"/>, null for one that is not there.</summary>
    public static Func<int, ICdTrack?> In(string folder) => track => Open(folder, track);

    /// <summary>The file a track is played from, or null.</summary>
    public static string? Find(string folder, int track)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.EnumerateFiles(folder))
        {
            paths.TryAdd(Path.GetFileName(path), path);
        }

        return Match(paths.Keys, track) is { } name ? paths[name] : null;
    }

    /// <summary>A track opened from its file in a folder, decoded as its extension says; null when there is none.</summary>
    public static ICdTrack? Open(string folder, int track)
        => Find(folder, track) is { } path ? Decode(path, File.OpenRead(path)) : null;

    /// <summary>The first of the names ScummVM tries that is among <paramref name="names"/>, as it is spelled there.</summary>
    private static string? Match(IEnumerable<string> names, int track)
    {
        var present = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names)
        {
            present.TryAdd(name, name);
        }

        foreach (string candidate in new[] { $"track{track}", $"track{track:00}", $"track_{track}", $"track_{track:00}" })
        {
            foreach (var (extension, _) in Decoders)
            {
                if (present.TryGetValue(candidate + extension, out var name))
                {
                    return name;
                }
            }
        }

        return null;
    }

    private static ICdTrack Decode(string name, Stream stream)
        => Decoders.First(d => name.EndsWith(d.Extension, StringComparison.OrdinalIgnoreCase)).Open(stream);
}
