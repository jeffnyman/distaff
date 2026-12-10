namespace Distaff.Audio.Vorbis;

/// <summary>
/// A Vorbis codebook (the spec's section 3): a Huffman tree of codewords assigned from their
/// lengths, and for most books a table of vectors each entry stands for.
/// </summary>
internal sealed class Codebook
{
    // the tree, two slots a node: 0 for none, a node's index above 0, an entry's ~number below
    private readonly List<int> _tree = [0, 0];
    private readonly List<bool> _full = [false];
    private readonly int _single = -1;

    internal Codebook(int dimensions, int entries, byte[] lengths)
    {
        Dimensions = dimensions;
        Entries = entries;

        int used = 0, last = -1;
        for (int i = 0; i < entries; i++)
        {
            if (lengths[i] != 0)
            {
                used++;
                last = i;
            }
        }

        // one used entry: a codeword of length 1 whose bit reads either way (the 2015 errata)
        if (used == 1)
        {
            if (lengths[last] != 1)
            {
                throw new InvalidDataException("A Vorbis codebook's single codeword is not one bit long.");
            }

            _single = last;
            return;
        }

        // each entry in turn takes the lowest codeword of its length still free: the leftmost slot
        // at that depth
        for (int i = 0; i < entries; i++)
        {
            if (lengths[i] != 0 && !Insert(0, lengths[i], i))
            {
                throw new InvalidDataException("A Vorbis codebook's codeword lengths overfill its tree.");
            }
        }
    }

    /// <summary>The scalars in each entry's vector.</summary>
    public int Dimensions { get; }

    /// <summary>The number of entries.</summary>
    public int Entries { get; }

    /// <summary>Each entry's vector, <see cref="Dimensions"/> values an entry; null for a book without one.</summary>
    public float[]? Values { get; private init; }

    /// <summary>Reads a codebook from the setup header (section 3.2.1).</summary>
    public static Codebook Read(PacketBits bits)
    {
        if (bits.Read(24) != 0x564342)
        {
            throw new InvalidDataException("A Vorbis codebook does not begin with its sync pattern.");
        }

        int dimensions = (int)bits.Read(16);
        int entries = (int)bits.Read(24);
        var lengths = new byte[entries];
        if (!bits.ReadFlag())
        {
            bool sparse = bits.ReadFlag();
            for (int i = 0; i < entries; i++)
            {
                if (!sparse || bits.ReadFlag())
                {
                    lengths[i] = (byte)(bits.Read(5) + 1);
                }
            }
        }
        else
        {
            int entry = 0;
            int length = (int)bits.Read(5) + 1;
            while (entry < entries)
            {
                int number = (int)bits.Read(PacketBits.ILog(entries - entry));
                if (entry + number > entries || length > 32)
                {
                    throw new InvalidDataException("A Vorbis codebook's ordered lengths run past its entries.");
                }

                lengths.AsSpan(entry, number).Fill((byte)length);
                entry += number;
                length++;
            }
        }

        float[]? values = null;
        int lookupType = (int)bits.Read(4);
        if (lookupType is 1 or 2)
        {
            float minimum = Float32Unpack(bits.Read(32));
            float delta = Float32Unpack(bits.Read(32));
            int valueBits = (int)bits.Read(4) + 1;
            bool sequence = bits.ReadFlag();
            long lookupValues = lookupType == 1 ? Lookup1Values(entries, dimensions) : (long)entries * dimensions;
            var multiplicands = new uint[lookupValues];
            for (long i = 0; i < lookupValues; i++)
            {
                multiplicands[i] = bits.Read(valueBits);
            }

            values = new float[(long)entries * dimensions];
            for (int entry = 0; entry < entries; entry++)
            {
                float last = 0;
                long divisor = 1;
                for (int i = 0; i < dimensions; i++)
                {
                    long offset = lookupType == 1 ? entry / divisor % lookupValues : (long)entry * dimensions + i;
                    float value = multiplicands[offset] * delta + minimum + last;
                    values[(long)entry * dimensions + i] = value;
                    if (sequence)
                    {
                        last = value;
                    }

                    divisor *= lookupValues;
                }
            }
        }
        else if (lookupType != 0)
        {
            throw new InvalidDataException($"A Vorbis codebook has lookup type {lookupType}.");
        }

        if (bits.EndOfPacket)
        {
            throw new InvalidDataException("The Vorbis setup header ends inside a codebook.");
        }

        return new Codebook(dimensions, entries, lengths) { Values = values };
    }

    /// <summary>Reads a codeword and gives its entry number (scalar context); -1 at the packet's end or for a codeword the tree lacks.</summary>
    public int DecodeScalar(PacketBits bits)
    {
        if (_single >= 0)
        {
            bits.Read(1);
            return bits.EndOfPacket ? -1 : _single;
        }

        int node = 0;
        while (true)
        {
            uint bit = bits.Read(1);
            if (bits.EndOfPacket)
            {
                return -1;
            }

            int next = _tree[node * 2 + (int)bit];
            if (next < 0)
            {
                return ~next;
            }

            if (next == 0)
            {
                return -1;
            }

            node = next;
        }
    }

    /// <summary>A Vorbis float: a 21-bit mantissa, its sign, and a 10-bit exponent biased by 788 (<c>float32_unpack</c>).</summary>
    internal static float Float32Unpack(uint x)
    {
        double mantissa = x & 0x1FFFFF;
        if ((x & 0x80000000) != 0)
        {
            mantissa = -mantissa;
        }

        int exponent = (int)((x & 0x7FE00000) >> 21);
        return (float)Math.ScaleB(mantissa, exponent - 788);
    }

    /// <summary>The greatest whole number whose <paramref name="dimensions"/>th power is no more than <paramref name="entries"/> (<c>lookup1_values</c>).</summary>
    internal static long Lookup1Values(int entries, int dimensions)
    {
        long r = (long)Math.Floor(Math.Pow(entries, 1.0 / dimensions));
        while (Power(r + 1, dimensions) <= entries)
        {
            r++;
        }

        while (r > 0 && Power(r, dimensions) > entries)
        {
            r--;
        }

        return r;

        static double Power(long b, int e) => Math.Pow(b, e);
    }

    /// <summary>Puts <paramref name="entry"/> in the leftmost free slot <paramref name="depth"/> levels below <paramref name="node"/>.</summary>
    private bool Insert(int node, int depth, int entry)
    {
        for (int bit = 0; bit < 2; bit++)
        {
            int slot = node * 2 + bit;
            int child = _tree[slot];
            if (child < 0)
            {
                continue;
            }

            if (depth == 1)
            {
                if (child != 0)
                {
                    continue;
                }

                _tree[slot] = ~entry;
            }
            else
            {
                if (child == 0)
                {
                    child = _full.Count;
                    _full.Add(false);
                    _tree.Add(0);
                    _tree.Add(0);
                    _tree[slot] = child;
                }

                if (_full[child] || !Insert(child, depth - 1, entry))
                {
                    continue;
                }
            }

            _full[node] = IsFull(_tree[node * 2]) && IsFull(_tree[node * 2 + 1]);
            return true;
        }

        return false;
    }

    private bool IsFull(int child) => child < 0 || (child > 0 && _full[child]);
}
