namespace Distaff.Audio.Vorbis;

/// <summary>
/// Reads a Vorbis packet's bits, least significant first within each byte (the spec's section 2,
/// "Bitpacking Convention"). A read past the end gives zero and sets <see cref="EndOfPacket"/>.
/// </summary>
internal sealed class PacketBits
{
    private byte[] _data = [];
    private int _length;
    private long _bit;

    /// <summary>A read ran past the packet's end.</summary>
    public bool EndOfPacket { get; private set; }

    /// <summary>Starts on a packet: the first <paramref name="length"/> bytes of <paramref name="data"/>.</summary>
    public void Reset(byte[] data, int length)
    {
        _data = data;
        _length = length;
        _bit = 0;
        EndOfPacket = false;
    }

    /// <summary>The next <paramref name="count"/> bits (0 to 32) as an unsigned number.</summary>
    public uint Read(int count)
    {
        if (count == 0)
        {
            return 0;
        }

        if (_bit + count > (long)_length * 8)
        {
            EndOfPacket = true;
            _bit = (long)_length * 8;
            return 0;
        }

        uint value = 0;
        int got = 0;
        while (got < count)
        {
            int at = (int)(_bit >> 3);
            int shift = (int)(_bit & 7);
            int take = Math.Min(8 - shift, count - got);
            value |= (uint)((_data[at] >> shift) & ((1 << take) - 1)) << got;
            got += take;
            _bit += take;
        }

        return value;
    }

    /// <summary>The next bit as a flag.</summary>
    public bool ReadFlag() => Read(1) != 0;

    /// <summary>The position of the highest set bit, 1 for 1, 0 for 0 and below (<c>ilog</c>).</summary>
    public static int ILog(long value)
    {
        int bits = 0;
        while (value > 0)
        {
            bits++;
            value >>= 1;
        }

        return bits;
    }
}
