namespace Distaff.Audio.Vorbis;

/// <summary>
/// The inverse MDCT of one block size: <c>y[n] = sum of X[k] cos(2 pi / N (n + 1/2 + N/4)(k + 1/2))</c>
/// for N outputs from N/2 inputs. Computed as a DCT-IV of the inputs, by a complex FFT of a quarter
/// the block, and unfolded into the block by the DCT-IV's symmetries.
/// </summary>
internal sealed class Imdct
{
    private readonly int _n;
    private readonly int _half;
    private readonly int _quarter;
    private readonly float[] _preCos;
    private readonly float[] _preSin;
    private readonly float[] _postCos;
    private readonly float[] _postSin;
    private readonly float[] _twiddleCos;
    private readonly float[] _twiddleSin;
    private readonly int[] _reverse;
    private readonly float[] _re;
    private readonly float[] _im;
    private readonly float[] _dct;

    public Imdct(int n)
    {
        _n = n;
        _half = n / 2;
        _quarter = n / 4;
        int m = _half, p = _quarter;
        _preCos = new float[p];
        _preSin = new float[p];
        _postCos = new float[p];
        _postSin = new float[p];
        for (int i = 0; i < p; i++)
        {
            double pre = -Math.PI * (4 * i + 1) / (4.0 * m);
            _preCos[i] = (float)Math.Cos(pre);
            _preSin[i] = (float)Math.Sin(pre);
            double post = -Math.PI * i / m;
            _postCos[i] = (float)Math.Cos(post);
            _postSin[i] = (float)Math.Sin(post);
        }

        _twiddleCos = new float[p / 2];
        _twiddleSin = new float[p / 2];
        for (int i = 0; i < p / 2; i++)
        {
            double angle = -2 * Math.PI * i / p;
            _twiddleCos[i] = (float)Math.Cos(angle);
            _twiddleSin[i] = (float)Math.Sin(angle);
        }

        int bits = PacketBits.ILog(p) - 1;
        _reverse = new int[p];
        for (int i = 0; i < p; i++)
        {
            int r = 0;
            for (int b = 0; b < bits; b++)
            {
                r |= ((i >> b) & 1) << (bits - 1 - b);
            }

            _reverse[i] = r;
        }

        _re = new float[p];
        _im = new float[p];
        _dct = new float[m];
    }

    /// <summary>Transforms <paramref name="input"/> (N/2 values) into <paramref name="output"/> (N values).</summary>
    public void Inverse(ReadOnlySpan<float> input, Span<float> output)
    {
        int m = _half, p = _quarter;

        // DCT-IV: pair the even inputs with the odd ones from the top, rotate, FFT, rotate back
        for (int i = 0; i < p; i++)
        {
            float a = input[2 * i], b = input[m - 1 - 2 * i];
            int r = _reverse[i];
            _re[r] = a * _preCos[i] - b * _preSin[i];
            _im[r] = a * _preSin[i] + b * _preCos[i];
        }

        for (int size = 2; size <= p; size *= 2)
        {
            int halfSize = size / 2, stride = p / size;
            for (int start = 0; start < p; start += size)
            {
                for (int j = 0; j < halfSize; j++)
                {
                    float c = _twiddleCos[j * stride], s = _twiddleSin[j * stride];
                    int top = start + j, bottom = top + halfSize;
                    float tr = _re[bottom] * c - _im[bottom] * s;
                    float ti = _re[bottom] * s + _im[bottom] * c;
                    _re[bottom] = _re[top] - tr;
                    _im[bottom] = _im[top] - ti;
                    _re[top] += tr;
                    _im[top] += ti;
                }
            }
        }

        for (int k = 0; k < p; k++)
        {
            float wr = _re[k] * _postCos[k] - _im[k] * _postSin[k];
            float wi = _re[k] * _postSin[k] + _im[k] * _postCos[k];
            _dct[2 * k] = wr;
            _dct[m - 1 - 2 * k] = -wi;
        }

        // the block: the DCT-IV's output read from a quarter in, mirrored and negated past its end
        int q = m / 2;
        for (int i = 0; i < q; i++)
        {
            output[i] = _dct[i + q];
        }

        for (int i = q; i < 3 * q; i++)
        {
            output[i] = -_dct[3 * q - 1 - i];
        }

        for (int i = 3 * q; i < _n; i++)
        {
            output[i] = -_dct[i - 3 * q];
        }
    }
}
