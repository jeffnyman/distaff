using System.Runtime.InteropServices;
using Distaff.Scumm.Graphics;

namespace Distaff.Host.Browser;

/// <summary>Writes a frame's colours as the RGBA bytes a canvas takes.</summary>
internal static class FrameConverter
{
    /// <summary>Writes the colours as RGBA, opaque; the destination holds four bytes per pixel.</summary>
    public static void Convert(ReadOnlySpan<Rgb> pixels, Span<byte> rgba)
    {
        var dst = MemoryMarshal.Cast<byte, uint>(rgba);
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            // little-endian RGBA, the byte order ImageData expects
            dst[i] = c.R | (uint)c.G << 8 | (uint)c.B << 16 | 0xFF000000;
        }
    }
}
