using Distaff.Scumm.Sound;
using NVorbis;

namespace Distaff.Audio;

/// <summary>A CD track in Ogg Vorbis, decoded by NVorbis (ScummVM's <c>makeVorbisStream</c>, on libvorbis).</summary>
/// <remarks>
/// NVorbis 0.10.5 gives up on some seeks that libvorbis makes: to the start of a file it has not
/// read yet, and into a page whose granule position does not match its packets (some of the
/// FM Towns tracks in circulation). A seek it gives up on starts again from the file's start,
/// or from a point further back that it does seek to, and decodes forward to the frame asked for.
/// </remarks>
internal sealed class VorbisTrack : ICdTrack
{
    private readonly Stream _stream;
    private VorbisReader _reader;
    private long? _frames;
    private float[]? _skip;

    public VorbisTrack(Stream stream)
    {
        _stream = stream;
        _reader = new VorbisReader(stream, closeOnDispose: false);
    }

    public int SampleRate => _reader.SampleRate;

    public int Channels => _reader.Channels;

    public long Frames => _frames ??= _reader.TotalSamples;

    public void Seek(long frame)
    {
        for (long back = 0; ; back = back == 0 ? SampleRate : back * 2)
        {
            long from = Math.Max(0, frame - back);
            if (from == 0)
            {
                Reopen();
                Skip(frame);
                return;
            }

            try
            {
                _reader.SamplePosition = from;
                Skip(frame - from);
                return;
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException)
            {
                Reopen();
            }
        }
    }

    public int Read(Span<float> interleaved) => _reader.ReadSamples(interleaved) / Channels;

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }

    private void Reopen()
    {
        _reader.Dispose();
        _stream.Position = 0;
        _reader = new VorbisReader(_stream, closeOnDispose: false);
    }

    private void Skip(long frames)
    {
        _skip ??= new float[4096 * Channels];
        while (frames > 0)
        {
            int read = Read(_skip.AsSpan(0, (int)Math.Min(4096, frames) * Channels));
            if (read == 0)
            {
                return;
            }

            frames -= read;
        }
    }
}
