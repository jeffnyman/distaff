namespace Distaff.Audio.Vorbis;

/// <summary>
/// A Vorbis I decoder (<see href="https://xiph.org/vorbis/doc/Vorbis_I_spec.html">the Vorbis I
/// specification</see>): the three header packets set it up, and each audio packet then gives the
/// samples finished by overlapping it with the one before. Floor type 0, which no encoder has
/// written since libvorbis 1.0, is refused.
/// </summary>
internal sealed class VorbisDecoder
{
    private readonly PacketBits _bits = new();
    private readonly Codebook[] _codebooks;
    private readonly Floor1[] _floors;
    private readonly Residue[] _residues;
    private readonly Mapping[] _mappings;
    private readonly (bool Long, int Mapping)[] _modes;
    private readonly int _modeBits;
    private readonly Imdct[] _imdct;
    private readonly float[][] _slopes;

    // per channel: the floor's points, its spectrum, and the windowed blocks before and now
    private readonly int[][] _floorY;
    private readonly bool[][] _step2;
    private readonly bool[] _unused;
    private readonly bool[] _noResidue;
    private readonly float[][] _spectrum;
    private readonly float[][] _curve;
    private float[][] _previous;
    private float[][] _current;
    private int _previousSize;

    private readonly float[][] _submapVectors;
    private readonly bool[] _submapSkip;

    /// <summary>Sets up from the identification, comment and setup headers, in that order.</summary>
    public VorbisDecoder(byte[] identification, int identificationLength, byte[] setup, int setupLength)
    {
        var bits = _bits;
        bits.Reset(identification, identificationLength);
        Header(bits, 1);
        if (bits.Read(32) != 0)
        {
            throw new InvalidDataException("The Vorbis stream is not version 0.");
        }

        Channels = (int)bits.Read(8);
        SampleRate = (int)bits.Read(32);
        bits.Read(32);
        bits.Read(32);
        bits.Read(32);
        int size0 = 1 << (int)bits.Read(4);
        int size1 = 1 << (int)bits.Read(4);
        if (Channels == 0 || SampleRate == 0 || size0 < 64 || size1 > 8192 || size0 > size1 || !bits.ReadFlag() || bits.EndOfPacket)
        {
            throw new InvalidDataException("The Vorbis identification header is not valid.");
        }

        BlockSizes = [size0, size1];

        bits.Reset(setup, setupLength);
        Header(bits, 5);
        _codebooks = new Codebook[bits.Read(8) + 1];
        for (int i = 0; i < _codebooks.Length; i++)
        {
            _codebooks[i] = Codebook.Read(bits);
        }

        int times = (int)bits.Read(6) + 1;
        for (int i = 0; i < times; i++)
        {
            if (bits.Read(16) != 0)
            {
                throw new InvalidDataException("A Vorbis time-domain transform is not the placeholder.");
            }
        }

        _floors = new Floor1[bits.Read(6) + 1];
        for (int i = 0; i < _floors.Length; i++)
        {
            int type = (int)bits.Read(16);
            _floors[i] = type switch
            {
                1 => Floor1.Read(bits, _codebooks.Length),
                0 => throw new NotSupportedException("The Ogg Vorbis file uses floor type 0, which Distaff does not decode."),
                _ => throw new InvalidDataException($"A Vorbis floor has type {type}."),
            };
        }

        _residues = new Residue[bits.Read(6) + 1];
        for (int i = 0; i < _residues.Length; i++)
        {
            int type = (int)bits.Read(16);
            _residues[i] = type <= 2
                ? Residue.Read(type, bits, _codebooks)
                : throw new InvalidDataException($"A Vorbis residue has type {type}.");
        }

        _mappings = new Mapping[bits.Read(6) + 1];
        for (int i = 0; i < _mappings.Length; i++)
        {
            _mappings[i] = Mapping.Read(bits, Channels, _floors.Length, _residues.Length);
        }

        _modes = new (bool, int)[bits.Read(6) + 1];
        for (int i = 0; i < _modes.Length; i++)
        {
            bool blockFlag = bits.ReadFlag();
            uint windowType = bits.Read(16), transformType = bits.Read(16);
            int mapping = (int)bits.Read(8);
            if (windowType != 0 || transformType != 0 || mapping >= _mappings.Length)
            {
                throw new InvalidDataException("A Vorbis mode is not valid.");
            }

            _modes[i] = (blockFlag, mapping);
        }

        if (!bits.ReadFlag() || bits.EndOfPacket)
        {
            throw new InvalidDataException("The Vorbis setup header does not end with its framing bit.");
        }

        _modeBits = PacketBits.ILog(_modes.Length - 1);
        _imdct = [new Imdct(size0), new Imdct(size1)];
        _slopes = [Slope(size0 / 2), Slope(size1 / 2)];

        int points = _floors.Max(f => f.Points);
        _floorY = [.. Enumerable.Range(0, Channels).Select(_ => new int[points])];
        _step2 = [.. Enumerable.Range(0, Channels).Select(_ => new bool[points])];
        _unused = new bool[Channels];
        _noResidue = new bool[Channels];
        _spectrum = [.. Enumerable.Range(0, Channels).Select(_ => new float[size1 / 2])];
        _curve = [.. Enumerable.Range(0, Channels).Select(_ => new float[size1 / 2])];
        _previous = [.. Enumerable.Range(0, Channels).Select(_ => new float[size1])];
        _current = [.. Enumerable.Range(0, Channels).Select(_ => new float[size1])];
        _submapVectors = new float[Channels][];
        _submapSkip = new bool[Channels];
        Output = new float[size1 / 2 * Channels];
    }

    /// <summary>1 or more.</summary>
    public int Channels { get; }

    /// <summary>Sample frames a second.</summary>
    public int SampleRate { get; }

    /// <summary>The short and the long block size.</summary>
    public int[] BlockSizes { get; }

    /// <summary>The samples the last packet finished, interleaved; <see cref="Decode"/> gives how many frames.</summary>
    public float[] Output { get; }

    /// <summary>Forgets the block before, so the next packet only primes the overlap (after a seek or a gap).</summary>
    public void Restart() => _previousSize = 0;

    /// <summary>
    /// The block size an audio packet codes, from its mode, without decoding it; 0 for a packet
    /// that is not audio.
    /// </summary>
    public int BlockSize(byte[] packet, int length)
    {
        _bits.Reset(packet, length);
        if (_bits.ReadFlag())
        {
            return 0;
        }

        int mode = (int)_bits.Read(_modeBits);
        return _bits.EndOfPacket || mode >= _modes.Length ? 0 : BlockSizes[_modes[mode].Long ? 1 : 0];
    }

    /// <summary>
    /// Decodes an audio packet (section 4.3) and gives the frames it finishes into
    /// <see cref="Output"/>: none for the first after a restart, or for a packet that is not audio.
    /// </summary>
    public int Decode(byte[] packet, int length)
    {
        var bits = _bits;
        bits.Reset(packet, length);
        if (bits.ReadFlag())
        {
            return 0;
        }

        int modeNumber = (int)bits.Read(_modeBits);
        if (modeNumber >= _modes.Length)
        {
            return 0;
        }

        var (isLong, mappingNumber) = _modes[modeNumber];
        int n = BlockSizes[isLong ? 1 : 0];
        bool previousLong = true, nextLong = true;
        if (isLong)
        {
            previousLong = bits.ReadFlag();
            nextLong = bits.ReadFlag();
        }

        if (bits.EndOfPacket)
        {
            return 0;
        }

        var mapping = _mappings[mappingNumber];
        int half = n / 2;

        // floors, in channel order
        for (int ch = 0; ch < Channels; ch++)
        {
            var floor = _floors[mapping.SubmapFloor[mapping.Mux[ch]]];
            _unused[ch] = !floor.Decode(bits, _codebooks, _floorY[ch]);
        }

        // a coupled pair is decoded if either of its channels is used
        var noResidue = _noResidue;
        Array.Copy(_unused, noResidue, Channels);
        for (int i = 0; i < mapping.Magnitude.Length; i++)
        {
            int m = mapping.Magnitude[i], a = mapping.Angle[i];
            if (!noResidue[m] || !noResidue[a])
            {
                noResidue[m] = noResidue[a] = false;
            }
        }

        // residues, in submap order
        for (int submap = 0; submap < mapping.SubmapResidue.Length; submap++)
        {
            int count = 0;
            for (int ch = 0; ch < Channels; ch++)
            {
                if (mapping.Mux[ch] == submap)
                {
                    _submapVectors[count] = _spectrum[ch];
                    _submapSkip[count] = noResidue[ch];
                    count++;
                }
            }

            _residues[mapping.SubmapResidue[submap]].Decode(bits, _codebooks, _submapVectors, _submapSkip, count, half);
        }

        // inverse coupling, from the last step back
        for (int i = mapping.Magnitude.Length - 1; i >= 0; i--)
        {
            var magnitude = _spectrum[mapping.Magnitude[i]];
            var angle = _spectrum[mapping.Angle[i]];
            for (int k = 0; k < half; k++)
            {
                float m = magnitude[k], a = angle[k];
                float newM, newA;
                if (m > 0)
                {
                    if (a > 0)
                    {
                        newM = m;
                        newA = m - a;
                    }
                    else
                    {
                        newA = m;
                        newM = m + a;
                    }
                }
                else if (a > 0)
                {
                    newM = m;
                    newA = m + a;
                }
                else
                {
                    newA = m;
                    newM = m - a;
                }

                magnitude[k] = newM;
                angle[k] = newA;
            }
        }

        // floor times residue, the inverse MDCT and the window
        int size = isLong ? 1 : 0;
        for (int ch = 0; ch < Channels; ch++)
        {
            var spectrum = _spectrum[ch];
            if (_unused[ch])
            {
                Array.Clear(spectrum, 0, half);
            }
            else
            {
                var curve = _curve[ch];
                _floors[mapping.SubmapFloor[mapping.Mux[ch]]].Synthesize(_floorY[ch], _step2[ch], half, curve);
                for (int k = 0; k < half; k++)
                {
                    spectrum[k] *= curve[k];
                }
            }

            var block = _current[ch];
            _imdct[size].Inverse(spectrum.AsSpan(0, half), block.AsSpan(0, n));
            ApplyWindow(block, n, isLong && !previousLong, isLong && !nextLong);
        }

        // overlap: from the centre of the block before to the centre of this one
        int frames = 0;
        if (_previousSize != 0)
        {
            int pn = _previousSize;
            frames = pn / 4 + n / 4;
            int start = n / 4 - pn / 4;
            for (int ch = 0; ch < Channels; ch++)
            {
                var current = _current[ch];
                var previous = _previous[ch];
                for (int i = 0; i < frames; i++)
                {
                    int c = start + i, p = pn / 2 + i;
                    float value = (c >= 0 ? current[c] : 0) + (p < pn ? previous[p] : 0);
                    Output[i * Channels + ch] = value;
                }
            }
        }

        (_previous, _current) = (_current, _previous);
        _previousSize = n;
        return frames;
    }

    private static void Header(PacketBits bits, int type)
    {
        if (bits.Read(8) != type || bits.Read(8) != 'v' || bits.Read(8) != 'o' || bits.Read(8) != 'r'
            || bits.Read(8) != 'b' || bits.Read(8) != 'i' || bits.Read(8) != 's')
        {
            throw new InvalidDataException($"The Ogg stream's Vorbis header {type} is missing.");
        }
    }

    /// <summary>The rising half of a window <paramref name="length"/> long: sin(pi/2 sin^2((i + 1/2) / length pi/2)).</summary>
    private static float[] Slope(int length)
    {
        var slope = new float[length];
        for (int i = 0; i < length; i++)
        {
            double s = Math.Sin((i + 0.5) / length * Math.PI / 2);
            slope[i] = (float)Math.Sin(Math.PI / 2 * s * s);
        }

        return slope;
    }

    /// <summary>
    /// The window (section 4.3.1): zero, the slope up, one, the slope down, zero. A long block
    /// beside a short one takes the short slope on that side, centred on its quarter.
    /// </summary>
    private void ApplyWindow(float[] block, int n, bool shortLeft, bool shortRight)
    {
        int short4 = BlockSizes[0] / 4;
        var (leftStart, leftEnd) = shortLeft ? (n / 4 - short4, n / 4 + short4) : (0, n / 2);
        var (rightStart, rightEnd) = shortRight ? (n * 3 / 4 - short4, n * 3 / 4 + short4) : (n / 2, n);
        var left = _slopes[leftEnd - leftStart == BlockSizes[0] / 2 ? 0 : 1];
        var right = _slopes[rightEnd - rightStart == BlockSizes[0] / 2 ? 0 : 1];

        Array.Clear(block, 0, leftStart);
        for (int i = leftStart; i < leftEnd; i++)
        {
            block[i] *= left[i - leftStart];
        }

        int rightLength = rightEnd - rightStart;
        for (int i = rightStart; i < rightEnd; i++)
        {
            block[i] *= right[rightLength - 1 - (i - rightStart)];
        }

        Array.Clear(block, rightEnd, n - rightEnd);
    }

    /// <summary>A channel mapping (section 4.2.4, "Mappings"): the coupling steps and each channel's submap.</summary>
    private sealed class Mapping
    {
        public int[] Magnitude { get; private init; } = [];

        public int[] Angle { get; private init; } = [];

        public int[] Mux { get; private init; } = [];

        public int[] SubmapFloor { get; private init; } = [];

        public int[] SubmapResidue { get; private init; } = [];

        public static Mapping Read(PacketBits bits, int channels, int floors, int residues)
        {
            if (bits.Read(16) != 0)
            {
                throw new InvalidDataException("A Vorbis mapping is not type 0.");
            }

            int submaps = bits.ReadFlag() ? (int)bits.Read(4) + 1 : 1;
            int steps = bits.ReadFlag() ? (int)bits.Read(8) + 1 : 0;
            int channelBits = PacketBits.ILog(channels - 1);
            var magnitude = new int[steps];
            var angle = new int[steps];
            for (int i = 0; i < steps; i++)
            {
                magnitude[i] = (int)bits.Read(channelBits);
                angle[i] = (int)bits.Read(channelBits);
                if (magnitude[i] == angle[i] || magnitude[i] >= channels || angle[i] >= channels)
                {
                    throw new InvalidDataException("A Vorbis coupling step is not valid.");
                }
            }

            if (bits.Read(2) != 0)
            {
                throw new InvalidDataException("A Vorbis mapping's reserved field is set.");
            }

            var mux = new int[channels];
            if (submaps > 1)
            {
                for (int i = 0; i < channels; i++)
                {
                    mux[i] = (int)bits.Read(4);
                    if (mux[i] >= submaps)
                    {
                        throw new InvalidDataException("A Vorbis channel names a submap that is not there.");
                    }
                }
            }

            var floor = new int[submaps];
            var residue = new int[submaps];
            for (int i = 0; i < submaps; i++)
            {
                bits.Read(8);
                floor[i] = (int)bits.Read(8);
                residue[i] = (int)bits.Read(8);
                if (floor[i] >= floors || residue[i] >= residues)
                {
                    throw new InvalidDataException("A Vorbis submap names a floor or residue that is not there.");
                }
            }

            return new Mapping { Magnitude = magnitude, Angle = angle, Mux = mux, SubmapFloor = floor, SubmapResidue = residue };
        }
    }
}
