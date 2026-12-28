using System.Runtime.InteropServices;
using SkiaSharp;

namespace RDCore.Forms.Avalonia.Design;

/// <summary>
/// A design picture: 32-bit BGRA, premultiplied, the top row first, with no gap between rows.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Scale">The pixels of one device-independent pixel.</param>
/// <param name="Pixels">The pixels, <c>Width * Height * 4</c> bytes.</param>
public sealed record DesignPicture(int Width, int Height, double Scale, byte[] Pixels)
{
    /// <summary>
    /// The picture as a PNG file's bytes.
    /// </summary>
    public byte[] ToPng()
    {
        var pinned = GCHandle.Alloc(Pixels, GCHandleType.Pinned);
        try
        {
            var info = new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var pixmap = new SKPixmap(info, pinned.AddrOfPinnedObject(), info.RowBytes);
            // the fastest level: a picture is made again at every change.
            using var data = pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 1));
            return data!.ToArray();
        }
        finally
        {
            pinned.Free();
        }
    }
}
