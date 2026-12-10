using System.Security.Cryptography;
using Distaff.Audio;
using Distaff.Audio.Vorbis;

namespace Distaff.Scumm.Tests;

/// <summary>
/// The Ogg Vorbis decoder, on the VGA CD release's track and the FM Towns release's tracks in Ogg
/// Vorbis. Checked once against ffmpeg's decoding of every one of those files, whole: the same
/// number of frames, and no 16-bit sample more than one step apart. Tests against the game data
/// pass without checking when it is absent.
/// </summary>
public class VorbisTrackTests
{
    /// <summary>The fast inverse MDCT gives the transform's definition, summed directly.</summary>
    [Theory]
    [InlineData(64)]
    [InlineData(256)]
    [InlineData(2048)]
    public void The_inverse_mdct_is_its_definition(int n)
    {
        var random = new Random(n);
        var input = new float[n / 2];
        for (int k = 0; k < input.Length; k++)
        {
            input[k] = (float)(random.NextDouble() * 2 - 1);
        }

        var output = new float[n];
        new Imdct(n).Inverse(input, output);
        for (int i = 0; i < n; i++)
        {
            double sum = 0;
            for (int k = 0; k < n / 2; k++)
            {
                sum += input[k] * Math.Cos(2 * Math.PI / n * (i + 0.5 + n / 4.0) * (k + 0.5));
            }

            Assert.True(Math.Abs(output[i] - sum) < 1e-3, $"{i}: {output[i]} against {sum}");
        }
    }

    /// <summary>Entries take codewords in order, each the lowest free of its length: the spec's own example (section 3.2.1).</summary>
    [Fact]
    public void Codewords_go_to_entries_as_the_spec_assigns_them()
    {
        var book = new Codebook(1, 8, [2, 4, 4, 4, 4, 2, 3, 3]);
        string[] codewords = ["00", "0100", "0101", "0110", "0111", "10", "110", "111"];
        int[] order = [7, 0, 5, 1, 6, 2, 3, 4];
        var bits = Pack(string.Concat(order.Select(e => codewords[e])));
        Assert.Equal(order, order.Select(_ => book.DecodeScalar(bits)));
    }

    /// <summary>A book with one used entry reads it from a single bit, whichever its value (the 2015 errata).</summary>
    [Fact]
    public void A_single_entry_book_reads_one_bit_either_way()
    {
        var book = new Codebook(1, 3, [0, 1, 0]);
        var bits = Pack("01");
        Assert.Equal([1, 1], new[] { book.DecodeScalar(bits), book.DecodeScalar(bits) });
    }

    /// <summary>The VGA CD's track: its length from the last page, and its first 30 seconds as 16-bit samples.</summary>
    [Fact]
    public void A_track_decodes_whole()
    {
        if (Open(GameFolders.Vga, 1) is not { } track)
        {
            return;
        }

        using (track)
        {
            Assert.Equal((44100, 2, 144595080L), (track.SampleRate, track.Channels, track.Frames));
            Assert.Equal("bff267cdc30c4627", Hash(Samples(track, 44100 * 30)));
        }
    }

    /// <summary>
    /// A seek lands on the sample a straight read reaches: the first a seek to the start of a
    /// track not read yet, then ahead, behind and late in the track.
    /// </summary>
    [Fact]
    public void A_seek_lands_on_its_sample()
    {
        if (Open(GameFolders.Vga, 1) is not { } whole || Open(GameFolders.Vga, 1) is not { } seeking)
        {
            return;
        }

        using (whole)
        using (seeking)
        {
            var all = Samples(whole, 44100 * 30);
            foreach (long at in (long[])[0, 44100 * 20 + 123, 4608, 44100 * 29, 1])
            {
                seeking.Seek(at);
                Assert.Equal(all.AsSpan((int)at * 2, 2000).ToArray(), Samples(seeking, 1000));
            }

            long late = seeking.Frames - 44100 * 60 + 77;
            seeking.Seek(late);
            var after = Samples(seeking, 1000);
            seeking.Seek(late - 5000);
            Assert.Equal(after, Samples(seeking, 6000)[10000..]);
        }
    }

    /// <summary>
    /// A page whose checksum fails is left out, and its packets with it: the samples before it
    /// come out as from the whole file, and reading goes on past it.
    /// </summary>
    [Fact]
    public void A_damaged_page_is_left_out()
    {
        if (GameFolders.Find(GameFolders.Vga) is not { } folder)
        {
            return;
        }

        byte[] data = File.ReadAllBytes(Path.Combine(folder, "Track1.ogg"))[..(1 << 20)];
        using var intact = new VorbisTrack(new MemoryStream(data));
        var before = Samples(intact, 44100 * 5);

        int damaged = 0;
        for (int at = data.Length / 2; damaged == 0; at++)
        {
            if (data[at] == 'O' && data[at + 1] == 'g' && data[at + 2] == 'g' && data[at + 3] == 'S')
            {
                damaged = at;
            }
        }

        data[damaged + 100] ^= 0xFF;
        using var track = new VorbisTrack(new MemoryStream(data));
        var samples = Samples(track, 44100 * 20);
        Assert.Equal(before, samples[..before.Length]);
        Assert.True(samples.Length > 44100 * 10 * 2);
    }

    /// <summary>
    /// The FM Towns tracks in Ogg Vorbis keep time with the FLAC copies: the same length, and the
    /// same music at the same frame far into a track (NVorbis lost 1024 frames 35 seconds into
    /// track 10).
    /// </summary>
    [Fact]
    public void The_fm_towns_tracks_in_ogg_vorbis_keep_time_with_the_flac_ones()
    {
        if (GameFolders.Find(GameFolders.FmTownsOgg) is null || GameFolders.Find(GameFolders.FmTowns) is not { } flacFolder
            || !File.Exists(Path.Combine(flacFolder, "Track1.flac")))
        {
            return;
        }

        for (int number = 1; number <= 16; number++)
        {
            using var ogg = Open(GameFolders.FmTownsOgg, number)!;
            using var flac = new FlacTrack(File.OpenRead(Path.Combine(flacFolder, $"Track{number}.flac")));
            Assert.Equal(flac.Frames, ogg.Frames);
        }

        using (var ogg = Open(GameFolders.FmTownsOgg, 10)!)
        using (var flac = new FlacTrack(File.OpenRead(Path.Combine(flacFolder, "Track10.flac"))))
        {
            foreach (int seconds in (int[])[30, 60, 140])
            {
                ogg.Seek(44100L * seconds);
                flac.Seek(44100L * seconds);
                var a = Samples(ogg, 22050);
                var b = Samples(flac, 22050);
                double ab = 0, aa = 0, bb = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    ab += (double)a[i] * b[i];
                    aa += (double)a[i] * a[i];
                    bb += (double)b[i] * b[i];
                }

                Assert.True(ab / Math.Sqrt(aa * bb) > 0.99, $"{seconds} s: {ab / Math.Sqrt(aa * bb)}");
            }
        }
    }

    /// <summary>A bit string, first bit first, as a packet: each byte filled from its least significant bit.</summary>
    private static PacketBits Pack(string bitString)
    {
        var bytes = new byte[(bitString.Length + 7) / 8];
        for (int i = 0; i < bitString.Length; i++)
        {
            if (bitString[i] == '1')
            {
                bytes[i / 8] |= (byte)(1 << (i % 8));
            }
        }

        var bits = new PacketBits();
        bits.Reset(bytes, bytes.Length);
        return bits;
    }

    /// <summary>Reads frames as the CD player takes them: 16-bit samples, rounded from a full scale of 32767.</summary>
    private static short[] Samples(Distaff.Scumm.Sound.ICdTrack track, long frames)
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

    private static string Hash(short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        return Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];
    }

    private static VorbisTrack? Open(string release, int number)
        => GameFolders.Find(release) is { } path && Path.Combine(path, $"Track{number}.ogg") is var file && File.Exists(file)
            ? new VorbisTrack(File.OpenRead(file))
            : null;
}
