using Distaff.Audio;
using NVorbis;

namespace Distaff.Scumm.Tests;

/// <summary>
/// The Ogg Vorbis tracks, on the VGA CD release's track. NVorbis gives up on some seeks; the track
/// starts again further back and decodes forward instead. Tests against the game data pass without
/// checking when it is absent.
/// </summary>
public class VorbisTrackTests
{
    /// <summary>
    /// A seek lands on the sample a straight read reaches, the first one a seek to the start of a
    /// track not yet read, which NVorbis alone gives up on (an index out of range).
    /// </summary>
    [Fact]
    public void A_seek_lands_on_its_sample()
    {
        if (Data() is not { } data)
        {
            return;
        }

        using (var reader = new VorbisReader(new MemoryStream(data), closeOnDispose: true))
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => reader.SamplePosition = 0);
        }

        using var whole = new VorbisTrack(new MemoryStream(data));
        using var seeking = new VorbisTrack(new MemoryStream(data));
        var all = Samples(whole, 44100 * 30);
        foreach (long at in (long[])[0, 44100 * 20 + 123, 4608, 44100 * 29, 1])
        {
            seeking.Seek(at);
            Assert.Equal(all.AsSpan((int)at * 2, 2000).ToArray(), Samples(seeking, 1000));
        }
    }

    /// <summary>
    /// A page whose granule position does not match its packets, as on some FM Towns tracks in
    /// circulation, makes NVorbis give up on a seek into it (invalid data); the track still lands
    /// on the sample a straight read reaches.
    /// </summary>
    [Fact]
    public void A_seek_into_a_page_whose_granule_position_is_wrong_still_lands()
    {
        if (Data() is not { } original)
        {
            return;
        }

        byte[] data = original[..(2 << 20)];
        var pages = Pages(data);
        int page = pages[pages.Count / 2];
        long granule = BitConverter.ToInt64(data, page + 6);
        BitConverter.GetBytes(granule - 604).CopyTo(data, page + 6);
        Crc(data, page);

        long at = granule - 300;
        using (var reader = new VorbisReader(new MemoryStream(data), closeOnDispose: true))
        {
            _ = reader.TotalSamples;
            Assert.Throws<InvalidDataException>(() => reader.SamplePosition = at);
        }

        using var whole = new VorbisTrack(new MemoryStream(data));
        using var seeking = new VorbisTrack(new MemoryStream(data));
        _ = seeking.Frames;
        var all = Samples(whole, at + 1000);
        seeking.Seek(at);
        Assert.Equal(all.AsSpan((int)at * 2, 2000).ToArray(), Samples(seeking, 1000));
    }

    private static short[] Samples(VorbisTrack track, long frames)
    {
        var floats = new float[frames * 2];
        int read = 0;
        while (read < frames)
        {
            int got = track.Read(floats.AsSpan(read * 2));
            if (got == 0)
            {
                break;
            }

            read += got;
        }

        return [.. floats.Take(read * 2).Select(f => (short)Math.Clamp((int)MathF.Floor(f * 32767f + 0.5f), short.MinValue, short.MaxValue))];
    }

    /// <summary>The offsets of the whole pages in <paramref name="data"/>.</summary>
    private static List<int> Pages(byte[] data)
    {
        var pages = new List<int>();
        for (int at = 0; at + 27 <= data.Length;)
        {
            int segments = data[at + 26];
            int length = 27 + segments;
            for (int i = 0; i < segments && at + 27 + i < data.Length; i++)
            {
                length += data[at + 27 + i];
            }

            if (at + length > data.Length)
            {
                break;
            }

            pages.Add(at);
            at += length;
        }

        return pages;
    }

    /// <summary>Puts right the checksum of the page at <paramref name="page"/>: CRC-32, polynomial 0x04C11DB7, not reflected.</summary>
    private static void Crc(byte[] data, int page)
    {
        int length = 27 + data[page + 26];
        for (int i = 0; i < data[page + 26]; i++)
        {
            length += data[page + 27 + i];
        }

        Array.Clear(data, page + 22, 4);
        uint crc = 0;
        for (int i = page; i < page + length; i++)
        {
            crc ^= (uint)data[i] << 24;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
            }
        }

        BitConverter.GetBytes(crc).CopyTo(data, page + 22);
    }

    private static byte[]? Data()
        => GameFolders.Find(GameFolders.Vga) is { } path && Path.Combine(path, "Track1.ogg") is var file && File.Exists(file)
            ? File.ReadAllBytes(file)
            : null;
}
