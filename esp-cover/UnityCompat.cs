using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class UnityCompat
{
    private static int trackedGuiDepth;
    private static bool? icallLoadImageSupported;

    internal static Vector2 GuiToScreenPoint(Vector2 point)
    {
        if(guiFrame)return RootPoint(point);
        var p = GUI.matrix.MultiplyPoint3x4(new Vector3(point.x, point.y, 0f));
        return new Vector2(p.x, p.y);
    }

    internal static Vector2 ScreenToGuiPoint(Vector2 point)
    {
        if(guiFrame)return LocalPoint(point);
        var p = GUI.matrix.inverse.MultiplyPoint3x4(new Vector3(point.x, point.y, 0f));
        return new Vector2(p.x, p.y);
    }

    internal static int GetGuiDepth() => trackedGuiDepth;

    internal static void SetGuiDepth(int value) => trackedGuiDepth = value;

    internal static bool LoadImage(Texture2D texture, byte[] data, bool markNonReadable = false)
    {
        if (texture == null || data == null || data.Length == 0) return false;
        if (icallLoadImageSupported != false)
        {
            try
            {
                bool ok = ImageConversion.LoadImage(texture, data, markNonReadable);
                icallLoadImageSupported = true;
                return ok;
            }
            catch
            {
                icallLoadImageSupported = false;
            }
        }
        return TryDecodePng(data, out int width, out int height, out var pixels)
            ? ApplyPixels(texture, width, height, pixels, markNonReadable)
            : OperatingSystem.IsWindows() && TryDecodeGdiPlus(data, out width, out height, out pixels) && ApplyPixels(texture, width, height, pixels, markNonReadable);
    }

    private static bool ApplyPixels(Texture2D texture, int width, int height, Color32[] pixels, bool markNonReadable)
    {
        bool mipmaps = texture.mipmapCount > 1;
        if (!texture.Reinitialize(width, height, TextureFormat.RGBA32, mipmaps))
            return false;
        texture.SetPixels32(pixels);
        texture.Apply(mipmaps, markNonReadable);
        return true;
    }

    private static bool TryDecodePng(byte[] data, out int width, out int height, out Color32[] pixels)
    {
        width = 0; height = 0; pixels = Array.Empty<Color32>();
        if (data.Length < 33 || data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47
            || data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A)
            return false;

        int pos = 8;
        int bitDepth = 0, colorType = 0, interlace = 0;
        byte[]? palette = null, trns = null;
        using var idat = new MemoryStream();
        bool hasIhdr = false;

        while (pos + 12 <= data.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4));
            if (len < 0 || pos + 12 + len > data.Length) return false;
            var type = data.AsSpan(pos + 4, 4);
            var chunk = data.AsSpan(pos + 8, len);
            pos += 12 + len;

            if (type.SequenceEqual("IHDR"u8))
            {
                if (len < 13) return false;
                width = BinaryPrimitives.ReadInt32BigEndian(chunk.Slice(0, 4));
                height = BinaryPrimitives.ReadInt32BigEndian(chunk.Slice(4, 4));
                bitDepth = chunk[8];
                colorType = chunk[9];
                interlace = chunk[12];
                if (width <= 0 || height <= 0 || chunk[10] != 0 || chunk[11] != 0 || bitDepth != 8 || interlace != 0)
                    return false;
                hasIhdr = true;
            }
            else if (type.SequenceEqual("PLTE"u8)) palette = chunk.ToArray();
            else if (type.SequenceEqual("tRNS"u8)) trns = chunk.ToArray();
            else if (type.SequenceEqual("IDAT"u8)) idat.Write(chunk);
            else if (type.SequenceEqual("IEND"u8)) break;
        }

        if (!hasIhdr || idat.Length == 0) return false;
        int bpp = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 0 };
        if (bpp == 0 || (colorType == 3 && palette == null)) return false;

        idat.Position = 0;
        int stride = checked(width * bpp);
        byte[] raw = new byte[checked(height * (stride + 1))];
        using (var zlib = new ZLibStream(idat, CompressionMode.Decompress, leaveOpen: true))
        {
            int total = 0;
            while (total < raw.Length)
            {
                int read = zlib.Read(raw, total, raw.Length - total);
                if (read <= 0) break;
                total += read;
            }
            if (total != raw.Length) return false;
        }

        byte[] prev = new byte[stride];
        byte[] curr = new byte[stride];
        pixels = new Color32[checked(width * height)];

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * (stride + 1);
            byte filter = raw[rowOffset];
            for (int x = 0; x < stride; x++)
            {
                byte v = raw[rowOffset + 1 + x];
                byte a = x >= bpp ? curr[x - bpp] : (byte)0;
                byte b = prev[x];
                byte c = x >= bpp ? prev[x - bpp] : (byte)0;
                curr[x] = filter switch
                {
                    0 => v,
                    1 => (byte)(v + a),
                    2 => (byte)(v + b),
                    3 => (byte)(v + ((a + b) >> 1)),
                    4 => (byte)(v + Paeth(a, b, c)),
                    _ => v
                };
            }

            int dstRow = (height - 1 - y) * width;
            for (int x = 0; x < width; x++)
            {
                int i = x * bpp;
                pixels[dstRow + x] = colorType switch
                {
                    0 => new Color32(curr[i], curr[i], curr[i], 255),
                    2 => new Color32(curr[i], curr[i + 1], curr[i + 2], 255),
                    3 => PaletteColor(palette!, trns, curr[i]),
                    4 => new Color32(curr[i], curr[i], curr[i], curr[i + 1]),
                    6 => new Color32(curr[i], curr[i + 1], curr[i + 2], curr[i + 3]),
                    _ => new Color32(0, 0, 0, 255)
                };
            }
            Buffer.BlockCopy(curr, 0, prev, 0, stride);
        }
        return true;
    }

    private static Color32 PaletteColor(byte[] palette, byte[]? trns, byte idx)
    {
        int p = idx * 3;
        if (p + 2 >= palette.Length) return new Color32(0, 0, 0, 255);
        byte a = trns != null && idx < trns.Length ? trns[idx] : (byte)255;
        return new Color32(palette[p], palette[p + 1], palette[p + 2], a);
    }

    private static byte Paeth(byte a, byte b, byte c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        return pb <= pc ? b : c;
    }

    private static bool TryDecodeGdiPlus(byte[] data, out int width, out int height, out Color32[] pixels)
    {
        width = 0; height = 0; pixels = Array.Empty<Color32>();
        IntPtr token = IntPtr.Zero, stream = IntPtr.Zero, bitmap = IntPtr.Zero;
        try
        {
            var input = new GdiplusStartupInput { GdiplusVersion = 1 };
            if (GdiplusStartup(out token, ref input, IntPtr.Zero) != 0) return false;
            IntPtr hMem = Marshal.AllocHGlobal(data.Length);
            try
            {
                Marshal.Copy(data, 0, hMem, data.Length);
                if (CreateStreamOnHGlobal(hMem, true, out stream) != 0)
                {
                    Marshal.FreeHGlobal(hMem);
                    return false;
                }
            }
            catch { Marshal.FreeHGlobal(hMem); throw; }

            if (GdipCreateBitmapFromStream(stream, out bitmap) != 0 || bitmap == IntPtr.Zero) return false;
            if (GdipGetImageWidth(bitmap, out uint w) != 0 || GdipGetImageHeight(bitmap, out uint h) != 0 || w == 0 || h == 0) return false;
            width = (int)w; height = (int)h;

            var rect = new GpRect(0, 0, width, height);
            if (GdipBitmapLockBits(bitmap, ref rect, 1, 0x26200A, out var bmpData) != 0) return false; // 32bppARGB
            try
            {
                pixels = new Color32[checked(width * height)];
                byte[] row = new byte[width * 4];
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(bmpData.Scan0 + y * bmpData.Stride, row, 0, row.Length);
                    int dstRow = (height - 1 - y) * width;
                    for (int x = 0; x < width; x++)
                    {
                        int i = x * 4;
                        pixels[dstRow + x] = new Color32(row[i + 2], row[i + 1], row[i], row[i + 3]);
                    }
                }
                return true;
            }
            finally { GdipBitmapUnlockBits(bitmap, ref bmpData); }
        }
        catch { return false; }
        finally
        {
            if (bitmap != IntPtr.Zero) GdipDisposeImage(bitmap);
            if (stream != IntPtr.Zero) Marshal.Release(stream);
            if (token != IntPtr.Zero) GdiplusShutdown(token);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiplusStartupInput { public uint GdiplusVersion; public IntPtr DebugEventCallback; public int SuppressBackgroundThread; public int SuppressExternalCodecs; }
    [StructLayout(LayoutKind.Sequential)]
    private struct GpRect(int x, int y, int w, int h) { public int X = x, Y = y, Width = w, Height = h; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapData { public uint Width, Height; public int Stride, PixelFormat; public IntPtr Scan0, Reserved; }

    [DllImport("ole32.dll")] private static extern int CreateStreamOnHGlobal(IntPtr hGlobal, bool fDeleteOnRelease, out IntPtr ppstm);
    [DllImport("gdiplus.dll")] private static extern int GdiplusStartup(out IntPtr token, ref GdiplusStartupInput input, IntPtr output);
    [DllImport("gdiplus.dll")] private static extern void GdiplusShutdown(IntPtr token);
    [DllImport("gdiplus.dll")] private static extern int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);
    [DllImport("gdiplus.dll")] private static extern int GdipGetImageWidth(IntPtr image, out uint width);
    [DllImport("gdiplus.dll")] private static extern int GdipGetImageHeight(IntPtr image, out uint height);
    [DllImport("gdiplus.dll")] private static extern int GdipBitmapLockBits(IntPtr bitmap, ref GpRect rect, uint flags, int format, out BitmapData lockedBitmapData);
    [DllImport("gdiplus.dll")] private static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref BitmapData lockedBitmapData);
    [DllImport("gdiplus.dll")] private static extern int GdipDisposeImage(IntPtr image);
}
