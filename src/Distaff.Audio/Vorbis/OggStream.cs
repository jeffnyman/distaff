namespace Distaff.Audio.Vorbis;

/// <summary>
/// The pages of an Ogg file's first logical stream (<see href="https://www.rfc-editor.org/rfc/rfc3533">RFC 3533</see>),
/// found once over the whole file, and its packets read from them. A page whose checksum fails is
/// left out, as libogg leaves it, and the packet it broke is dropped.
/// </summary>
internal sealed class OggStream
{
    private static readonly uint[] CrcTable = MakeCrcTable();

    private readonly byte[] _data;
    private readonly List<Page> _pages = [];
    private byte[] _packet = new byte[4096];

    public OggStream(byte[] data)
    {
        _data = data;
        uint? serial = null;
        int at = 0;
        while (at + 27 <= data.Length)
        {
            if (data[at] != 'O' || data[at + 1] != 'g' || data[at + 2] != 'g' || data[at + 3] != 'S' || data[at + 4] != 0)
            {
                at++;
                continue;
            }

            int segments = data[at + 26];
            int table = at + 27;
            if (table + segments > data.Length)
            {
                break;
            }

            int bodyLength = 0;
            for (int i = 0; i < segments; i++)
            {
                bodyLength += data[table + i];
            }

            int body = table + segments;
            if (body + bodyLength > data.Length || !CrcMatches(at, body + bodyLength - at))
            {
                at++;
                continue;
            }

            byte flags = data[at + 5];
            uint pageSerial = BitConverter.ToUInt32(data, at + 14);
            serial ??= pageSerial;
            if (pageSerial == serial)
            {
                _pages.Add(new Page(table, segments, body, BitConverter.ToInt64(data, at + 6), (flags & 1) != 0, BitConverter.ToUInt32(data, at + 18)));
                if ((flags & 4) != 0)
                {
                    break;
                }
            }

            at = body + bodyLength;
        }
    }

    /// <summary>The number of pages.</summary>
    public int PageCount => _pages.Count;

    /// <summary>The bytes of the packet read last.</summary>
    public byte[] Packet => _packet;

    /// <summary>A page's granule position: the samples finished after its last complete packet; -1 when none completes on it.</summary>
    public long Granule(int page) => _pages[page].Granule;

    /// <summary>Where the first packet to begin on <paramref name="page"/> starts: past the end of one carried over from the page before.</summary>
    public Cursor StartOf(int page)
    {
        var cursor = new Cursor(page, 0, 0);
        if (page < _pages.Count && _pages[page].Continued)
        {
            var p = _pages[page];
            while (cursor.Segment < p.Segments)
            {
                int lace = _data[p.Table + cursor.Segment];
                cursor = cursor with { Segment = cursor.Segment + 1, Offset = cursor.Offset + lace };
                if (lace < 255)
                {
                    break;
                }
            }
        }

        return cursor;
    }

    /// <summary>
    /// Reads the packet at <paramref name="cursor"/> into <see cref="Packet"/> and moves past it;
    /// false at the end of the stream. <paramref name="granule"/> is its page's granule position when
    /// it is the last packet to finish on that page, else -1; <paramref name="gap"/> is set when pages
    /// went missing before it.
    /// </summary>
    public bool Next(ref Cursor cursor, out int length, out long granule, out bool gap)
    {
        length = 0;
        granule = -1;
        gap = false;
        while (true)
        {
            if (cursor.Page >= _pages.Count)
            {
                return false;
            }

            var page = _pages[cursor.Page];
            if (cursor.Segment >= page.Segments)
            {
                int next = cursor.Page + 1;
                if (next >= _pages.Count)
                {
                    cursor = new Cursor(next, 0, 0);
                    return false;
                }

                bool missing = _pages[next].Sequence != page.Sequence + 1;
                if (missing || length == 0 || !_pages[next].Continued)
                {
                    gap |= missing;
                    length = 0;
                    cursor = StartOf(next);
                }
                else
                {
                    cursor = new Cursor(next, 0, 0);
                }

                continue;
            }

            int lace = _data[page.Table + cursor.Segment];
            if (length + lace > _packet.Length)
            {
                Array.Resize(ref _packet, Math.Max(_packet.Length * 2, length + lace));
            }

            Array.Copy(_data, page.Body + cursor.Offset, _packet, length, lace);
            length += lace;
            cursor = cursor with { Segment = cursor.Segment + 1, Offset = cursor.Offset + lace };
            if (lace < 255)
            {
                bool last = true;
                for (int s = cursor.Segment; s < page.Segments && last; s++)
                {
                    last = _data[page.Table + s] == 255;
                }

                granule = last ? page.Granule : -1;
                return true;
            }
        }
    }

    private bool CrcMatches(int at, int length)
    {
        uint crc = 0;
        for (int i = 0; i < length; i++)
        {
            byte b = i is >= 22 and < 26 ? (byte)0 : _data[at + i];
            crc = (crc << 8) ^ CrcTable[(crc >> 24) ^ b];
        }

        return crc == BitConverter.ToUInt32(_data, at + 22);
    }

    /// <summary>CRC-32 with the polynomial 0x04C11DB7, not reflected (RFC 3533, section 6).</summary>
    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint r = i << 24;
            for (int bit = 0; bit < 8; bit++)
            {
                r = (r & 0x80000000) != 0 ? (r << 1) ^ 0x04C11DB7 : r << 1;
            }

            table[i] = r;
        }

        return table;
    }

    /// <summary>A place in the stream: a page, a segment of its lacing, and that segment's byte in the page's body.</summary>
    public readonly record struct Cursor(int Page, int Segment, int Offset);

    private readonly record struct Page(int Table, int Segments, int Body, long Granule, bool Continued, uint Sequence);
}
