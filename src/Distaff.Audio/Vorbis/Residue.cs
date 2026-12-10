namespace Distaff.Audio.Vorbis;

/// <summary>
/// A residue configuration (the spec's section 8): the fine spectral detail, coded in partitions,
/// each classified and then coded in up to eight passes of vector-quantised books. Types 0 and 1
/// differ in how a partition's values interleave; type 2 codes the channels as one interleaved vector.
/// </summary>
internal sealed class Residue
{
    private readonly int _type;
    private readonly int _begin;
    private readonly int _end;
    private readonly int _partitionSize;
    private readonly int _classifications;
    private readonly int _classbook;
    private readonly int[][] _books;

    // working space: classifications by vector and partition, and the interleaved vector of type 2
    private int[][] _classes = [];
    private float[] _interleaved = [];

    private Residue(int type, PacketBits bits, Codebook[] codebooks)
    {
        _type = type;
        _begin = (int)bits.Read(24);
        _end = (int)bits.Read(24);
        _partitionSize = (int)bits.Read(24) + 1;
        _classifications = (int)bits.Read(6) + 1;
        _classbook = (int)bits.Read(8);
        if (_classbook >= codebooks.Length)
        {
            throw new InvalidDataException("A Vorbis residue names a codebook that is not there.");
        }

        var cascade = new int[_classifications];
        for (int i = 0; i < _classifications; i++)
        {
            int low = (int)bits.Read(3);
            int high = bits.ReadFlag() ? (int)bits.Read(5) : 0;
            cascade[i] = high * 8 + low;
        }

        _books = new int[_classifications][];
        for (int i = 0; i < _classifications; i++)
        {
            _books[i] = new int[8];
            for (int pass = 0; pass < 8; pass++)
            {
                if ((cascade[i] & (1 << pass)) == 0)
                {
                    _books[i][pass] = -1;
                    continue;
                }

                int book = (int)bits.Read(8);
                if (book >= codebooks.Length || codebooks[book].Values is null)
                {
                    throw new InvalidDataException("A Vorbis residue names a codebook without vectors.");
                }

                _books[i][pass] = book;
            }
        }
    }

    /// <summary>Reads a residue configuration of the given type from the setup header (section 8.6.1).</summary>
    public static Residue Read(int type, PacketBits bits, Codebook[] codebooks) => new(type, bits, codebooks);

    /// <summary>
    /// Decodes a submap's vectors from an audio packet (section 8.6.2), each <paramref name="n"/>
    /// long; a vector marked not to decode is zero. An end of packet keeps what was decoded.
    /// </summary>
    public void Decode(PacketBits bits, Codebook[] codebooks, float[][] vectors, bool[] doNotDecode, int count, int n)
    {
        for (int j = 0; j < count; j++)
        {
            vectors[j].AsSpan(0, n).Clear();
        }

        if (_type != 2)
        {
            DecodeVectors(bits, codebooks, vectors, doNotDecode, count, n);
            return;
        }

        bool any = false;
        for (int j = 0; j < count; j++)
        {
            any |= !doNotDecode[j];
        }

        if (!any)
        {
            return;
        }

        int length = n * count;
        if (_interleaved.Length < length)
        {
            _interleaved = new float[length];
        }

        Array.Clear(_interleaved, 0, length);
        DecodeVectors(bits, codebooks, [_interleaved], [false], 1, length);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < count; j++)
            {
                vectors[j][i] = _interleaved[i * count + j];
            }
        }
    }

    /// <summary>Types 0 and 1 over <paramref name="count"/> vectors of <paramref name="size"/>; type 2's single interleaved vector goes through as type 1.</summary>
    private void DecodeVectors(PacketBits bits, Codebook[] codebooks, float[][] vectors, bool[] doNotDecode, int count, int size)
    {
        int begin = Math.Min(_begin, size);
        int end = Math.Min(_end, size);
        var classbook = codebooks[_classbook];
        int perCodeword = classbook.Dimensions;
        int partitions = (end - begin) / _partitionSize;
        if (partitions <= 0)
        {
            return;
        }

        if (_classes.Length < count)
        {
            _classes = new int[count][];
        }

        for (int j = 0; j < count; j++)
        {
            if (_classes[j] is null || _classes[j].Length < partitions + perCodeword)
            {
                _classes[j] = new int[partitions + perCodeword];
            }
        }

        for (int pass = 0; pass < 8; pass++)
        {
            int partition = 0;
            while (partition < partitions)
            {
                if (pass == 0)
                {
                    for (int j = 0; j < count; j++)
                    {
                        if (doNotDecode[j])
                        {
                            continue;
                        }

                        int temp = classbook.DecodeScalar(bits);
                        if (temp < 0)
                        {
                            return;
                        }

                        for (int i = perCodeword - 1; i >= 0; i--)
                        {
                            _classes[j][i + partition] = temp % _classifications;
                            temp /= _classifications;
                        }
                    }
                }

                for (int i = 0; i < perCodeword && partition < partitions; i++, partition++)
                {
                    for (int j = 0; j < count; j++)
                    {
                        if (doNotDecode[j])
                        {
                            continue;
                        }

                        int book = _books[_classes[j][partition]][pass];
                        if (book >= 0 && !DecodePartition(bits, codebooks[book], vectors[j], begin + partition * _partitionSize))
                        {
                            return;
                        }
                    }
                }
            }
        }
    }

    /// <summary>Adds one partition's vectors into <paramref name="v"/> at <paramref name="offset"/>; false at the packet's end.</summary>
    private bool DecodePartition(PacketBits bits, Codebook book, float[] v, int offset)
    {
        int dimensions = book.Dimensions;
        var values = book.Values!;
        if (_type == 0)
        {
            int step = _partitionSize / dimensions;
            for (int i = 0; i < step; i++)
            {
                int entry = book.DecodeScalar(bits);
                if (entry < 0)
                {
                    return false;
                }

                for (int j = 0; j < dimensions; j++)
                {
                    v[offset + i + j * step] += values[entry * dimensions + j];
                }
            }

            return true;
        }

        for (int i = 0; i < _partitionSize;)
        {
            int entry = book.DecodeScalar(bits);
            if (entry < 0)
            {
                return false;
            }

            for (int j = 0; j < dimensions && i < _partitionSize; j++, i++)
            {
                v[offset + i] += values[entry * dimensions + j];
            }
        }

        return true;
    }
}
