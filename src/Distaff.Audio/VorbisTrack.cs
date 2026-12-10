using Distaff.Audio.Vorbis;
using Distaff.Scumm.Sound;

namespace Distaff.Audio;

/// <summary>
/// A CD track in Ogg Vorbis, as ScummVM plays a <c>track1.ogg</c> (<c>makeVorbisStream</c>, on
/// libvorbisfile), decoded by Distaff's own Vorbis decoder. The file is read whole. Samples are
/// counted from the first one the stream gives, as <c>ov_pcm_tell</c> counts them: a first page
/// whose granule position falls short of its samples trims the difference from the start, and the
/// last page's ends the track. A seek finds its place from the granule position of the first page
/// it decodes up to (<c>ov_pcm_seek</c>), and samples come out rounded to 16 bits as <c>ov_read</c>
/// rounds them.
/// </summary>
internal sealed class VorbisTrack : ICdTrack
{
    private readonly OggStream _ogg;
    private readonly VorbisDecoder _decoder;
    private readonly OggStream.Cursor _audio;
    private readonly long _base;
    private readonly long _firstFrame;

    private OggStream.Cursor _cursor;

    // decoded frames not read yet, and the frame the first of them is
    private float[] _pending = [];
    private int _pendingAt;
    private int _pendingCount;
    private long _position;

    public VorbisTrack(Stream stream)
    {
        byte[] data;
        using (stream)
        {
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            data = copy.ToArray();
        }

        _ogg = new OggStream(data);
        var cursor = _ogg.StartOf(0);
        if (!_ogg.Next(ref cursor, out int length, out _, out _))
        {
            throw new InvalidDataException("The file is not Ogg Vorbis.");
        }

        byte[] identification = _ogg.Packet[..length];
        if (!_ogg.Next(ref cursor, out _, out _, out _) || !_ogg.Next(ref cursor, out length, out _, out _))
        {
            throw new InvalidDataException("The Ogg Vorbis headers are incomplete.");
        }

        _decoder = new VorbisDecoder(identification, identification.Length, _ogg.Packet, length);
        _audio = cursor;

        // where the first samples sit: the first granule position, less the samples the packets
        // up to it give (the first gives none)
        long origin = 0;
        int previous = 0;
        long emitted = 0;
        while (_ogg.Next(ref cursor, out length, out long granule, out _))
        {
            int size = _decoder.BlockSize(_ogg.Packet, length);
            if (size != 0)
            {
                emitted += previous == 0 ? 0 : previous / 4 + size / 4;
                previous = size;
            }

            if (granule >= 0)
            {
                origin = granule - emitted;
                break;
            }
        }

        _base = Math.Max(origin, 0);
        _firstFrame = origin - _base;

        long last = 0;
        for (int page = _ogg.PageCount - 1; page >= 0; page--)
        {
            if (_ogg.Granule(page) >= 0)
            {
                last = _ogg.Granule(page);
                break;
            }
        }

        Frames = Math.Max(0, last - _base);
        Restart();
    }

    public int SampleRate => _decoder.SampleRate;

    public int Channels => _decoder.Channels;

    public long Frames { get; }

    public void Seek(long frame)
    {
        frame = Math.Clamp(frame, 0, Frames);
        long target = frame + _base;
        for (long margin = 2L * _decoder.BlockSizes[1]; ; margin *= 2)
        {
            // the last page finished well before the frame, and on from the first packet after it
            int page = -1;
            for (int p = _ogg.PageCount - 1; p > _audio.Page; p--)
            {
                long granule = _ogg.Granule(p - 1);
                if (granule >= 0 && granule <= target - margin)
                {
                    page = p;
                    break;
                }
            }

            if (page < 0)
            {
                break;
            }

            _cursor = _ogg.StartOf(page);
            _decoder.Restart();
            _pendingAt = _pendingCount = 0;
            long granuleAfter = -1;
            while (granuleAfter < 0 && _ogg.Next(ref _cursor, out int length, out long granule, out bool gap))
            {
                if (gap)
                {
                    _decoder.Restart();
                    _pendingCount = 0;
                }

                Append(_decoder.Decode(_ogg.Packet, length));
                granuleAfter = granule;
            }

            if (granuleAfter < 0)
            {
                break;
            }

            _position = granuleAfter - _base - _pendingCount;
            if (_position <= frame)
            {
                Discard(frame);
                return;
            }
        }

        Restart();
        Discard(frame);
    }

    public int Read(Span<float> interleaved)
    {
        int channels = Channels;
        int frames = interleaved.Length / channels;
        int done = 0;
        while (done < frames && _position < Frames)
        {
            if (_pendingCount == 0 && !DecodeNext())
            {
                break;
            }

            int count = (int)Math.Min(Math.Min(frames - done, _pendingCount), Frames - _position);
            var from = _pending.AsSpan((_pendingAt * channels), count * channels);
            var to = interleaved.Slice(done * channels, count * channels);
            for (int i = 0; i < from.Length; i++)
            {
                // ov_read: to 16 bits by 32768, rounded to nearest, clipped; the CD player takes
                // the 16-bit sample back by 32767
                to[i] = Math.Clamp(MathF.Round(from[i] * 32768f), -32768f, 32767f) / 32767f;
            }

            _pendingAt += count;
            _pendingCount -= count;
            _position += count;
            done += count;
        }

        return done;
    }

    public void Dispose()
    {
    }

    /// <summary>Back to the first audio packet.</summary>
    private void Restart()
    {
        _cursor = _audio;
        _decoder.Restart();
        _pendingAt = _pendingCount = 0;
        _position = _firstFrame;
        Discard(0);
    }

    /// <summary>Decodes the next packet into the pending frames; false at the end of the stream.</summary>
    private bool DecodeNext()
    {
        _pendingAt = _pendingCount = 0;
        while (_pendingCount == 0)
        {
            if (!_ogg.Next(ref _cursor, out int length, out _, out bool gap))
            {
                return false;
            }

            if (gap)
            {
                _decoder.Restart();
            }

            Append(_decoder.Decode(_ogg.Packet, length));
        }

        return true;
    }

    /// <summary>Adds the decoder's last frames to the pending ones.</summary>
    private void Append(int frames)
    {
        int channels = Channels;
        int end = (_pendingAt + _pendingCount) * channels;
        if (end + frames * channels > _pending.Length)
        {
            Array.Resize(ref _pending, Math.Max(_pending.Length * 2, end + frames * channels));
        }

        Array.Copy(_decoder.Output, 0, _pending, end, frames * channels);
        _pendingCount += frames;
    }

    /// <summary>Drops pending frames, decoding more as needed, until the next one is <paramref name="frame"/>.</summary>
    private void Discard(long frame)
    {
        while (_position < frame)
        {
            if (_pendingCount == 0 && !DecodeNext())
            {
                return;
            }

            int count = (int)Math.Min(_pendingCount, frame - _position);
            _pendingAt += count;
            _pendingCount -= count;
            _position += count;
        }
    }
}
