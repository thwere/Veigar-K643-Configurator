using System.Runtime.InteropServices;

namespace Veigar.Renderer.Core;

/// <summary>
/// An owned 32-bit pixel buffer. Pixels are stored in BGRA byte order,
/// which can be copied directly into a WPF PixelFormats.Bgra32 bitmap.
/// </summary>
public sealed class PixelFrame
{
    private readonly byte[] _buffer;

    public PixelFrame(int width, int height)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Frame width must be positive.");

        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Frame height must be positive.");

        Width = width;
        Height = height;
        Stride = checked(width * 4);
        _buffer = new byte[checked(Stride * height)];
    }

    public PixelFrame(int width, int height, ReadOnlySpan<byte> bgra32)
        : this(width, height)
    {
        if (bgra32.Length != _buffer.Length)
        {
            throw new ArgumentException(
                $"Expected {_buffer.Length} bytes for a {width}×{height} BGRA32 frame, received {bgra32.Length}.",
                nameof(bgra32));
        }

        bgra32.CopyTo(_buffer);
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    /// <summary>
    /// Gets the mutable BGRA32 pixel storage.
    /// The caller must not resize or retain the array beyond this frame's lifetime.
    /// </summary>
    public byte[] Buffer => _buffer;

    public void Clear(RendererColor color)
    {
        uint packedColor =
            ((uint)color.A << 24) |
            ((uint)color.R << 16) |
            ((uint)color.G << 8) |
            color.B;

        MemoryMarshal.Cast<byte, uint>(_buffer.AsSpan()).Fill(packedColor);
    }

    public void SetPixel(int x, int y, RendererColor color)
    {
        if ((uint)x >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(x));

        if ((uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(y));

        int offset = (y * Stride) + (x * 4);
        _buffer[offset] = color.B;
        _buffer[offset + 1] = color.G;
        _buffer[offset + 2] = color.R;
        _buffer[offset + 3] = color.A;
    }

    public RendererColor GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(x));

        if ((uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(y));

        int offset = (y * Stride) + (x * 4);
        return new RendererColor(
            _buffer[offset + 2],
            _buffer[offset + 1],
            _buffer[offset],
            _buffer[offset + 3]);
    }

    public PixelFrame Clone() => new(Width, Height, _buffer);
}
