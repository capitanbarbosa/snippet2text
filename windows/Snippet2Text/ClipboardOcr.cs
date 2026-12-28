using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Snippet2Text;

internal static class ClipboardOcr
{
    private static readonly string[] ImageExtensions =
    [
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".ico"
    ];

    private static uint _pngFormat;

    public static async Task<string> ExtractAsync(bool clean)
    {
        var encoded = ReadClipboardImage();
        if (encoded is null)
        {
            throw new OcrException("Copy an image first. Use Win+Shift+S, then try again.");
        }

        string text;
        try
        {
            text = await RecognizeAsync(encoded);
        }
        catch (OcrException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new OcrException("Couldn't read that image. " + ex.Message);
        }

        if (clean)
        {
            text = TextCleaner.Apply(text);
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new OcrException(clean
                ? "No letters or numbers were left after cleanup."
                : "Windows OCR did not find any text in that image.");
        }

        return text.Trim();
    }

    public static string EngineDescription()
    {
        var engine = CreateEngine();
        return engine is null
            ? "Windows OCR is not installed for this language."
            : "Windows OCR · " + engine.RecognizerLanguage.DisplayName;
    }

    public static void SetText(string text)
    {
        var bytes = Encoding.Unicode.GetBytes(text + "\0");
        if (!NativeMethods.TryOpenClipboard())
        {
            throw new OcrException("Couldn't update the clipboard. Try again.");
        }

        try
        {
            if (!NativeMethods.EmptyClipboard())
            {
                throw new OcrException("Couldn't update the clipboard. Try again.");
            }

            var memory = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)bytes.Length);
            if (memory == IntPtr.Zero)
            {
                throw new OcrException("Couldn't update the clipboard. Try again.");
            }

            var pointer = NativeMethods.GlobalLock(memory);
            if (pointer == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(memory);
                throw new OcrException("Couldn't update the clipboard. Try again.");
            }

            try
            {
                System.Runtime.InteropServices.Marshal.Copy(bytes, 0, pointer, bytes.Length);
            }
            finally
            {
                NativeMethods.GlobalUnlock(memory);
            }

            if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, memory) == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(memory);
                throw new OcrException("Couldn't update the clipboard. Try again.");
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static async Task<string> RecognizeAsync(byte[] encoded)
    {
        var engine = CreateEngine();
        if (engine is null)
        {
            throw new OcrException(
                "Windows OCR is not available. In Settings, open Time & language, Language & region, then add Optical character recognition for your language.");
        }

        using var bitmap = await DecodeAsync(encoded);
        var result = await engine.RecognizeAsync(bitmap);
        var lines = new List<string>();
        foreach (var line in result.Lines)
        {
            if (!string.IsNullOrWhiteSpace(line.Text))
            {
                lines.Add(line.Text.TrimEnd());
            }
        }

        return string.Join("\n", lines).Trim();
    }

    private static OcrEngine? CreateEngine()
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is not null)
        {
            return engine;
        }

        if (OcrEngine.AvailableRecognizerLanguages.Count == 0)
        {
            return null;
        }

        return OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
    }

    private static async Task<SoftwareBitmap> DecodeAsync(byte[] encoded)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(encoded.AsBuffer());
        stream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(stream);
        var width = decoder.PixelWidth;
        var height = decoder.PixelHeight;
        var transform = new BitmapTransform();
        var longSide = Math.Max(width, height);
        if (longSide > 0 && longSide < 800)
        {
            var scale = Math.Min(4d, 1000d / longSide);
            transform.ScaledWidth = (uint)Math.Max(1, Math.Round(width * scale));
            transform.ScaledHeight = (uint)Math.Max(1, Math.Round(height * scale));
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }
        else if (longSide > 2200)
        {
            var scale = 2200d / longSide;
            transform.ScaledWidth = (uint)Math.Max(1, Math.Round(width * scale));
            transform.ScaledHeight = (uint)Math.Max(1, Math.Round(height * scale));
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }

        return await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
    }

    private static byte[]? ReadClipboardImage()
    {
        if (!NativeMethods.TryOpenClipboard())
        {
            throw new OcrException("The clipboard is busy. Try again.");
        }

        try
        {
            var png = PngFormat();
            if (png != 0)
            {
                var pngBytes = CopyFormat(png);
                if (pngBytes is { Length: > 8 })
                {
                    return pngBytes;
                }
            }

            var dibV5 = CopyFormat(NativeMethods.CF_DIBV5);
            if (dibV5 is { Length: > 40 })
            {
                return DibToBmp(dibV5);
            }

            var dib = CopyFormat(NativeMethods.CF_DIB);
            if (dib is { Length: > 40 })
            {
                return DibToBmp(dib);
            }

            if (NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_HDROP))
            {
                var files = ReadDroppedFiles();
                foreach (var file in files)
                {
                    if (ImageExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
                        && File.Exists(file))
                    {
                        var info = new FileInfo(file);
                        if (info.Length is > 0 and < 40_000_000)
                        {
                            return File.ReadAllBytes(file);
                        }
                    }
                }
            }

            return null;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static uint PngFormat()
    {
        if (_pngFormat == 0)
        {
            _pngFormat = NativeMethods.RegisterClipboardFormat("PNG");
        }

        return _pngFormat;
    }

    private static byte[]? CopyFormat(uint format)
    {
        var handle = NativeMethods.GetClipboardData(format);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        var pointer = NativeMethods.GlobalLock(handle);
        if (pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var size = (int)Math.Min(NativeMethods.GlobalSize(handle), int.MaxValue);
            if (size <= 0)
            {
                return null;
            }

            var bytes = new byte[size];
            System.Runtime.InteropServices.Marshal.Copy(pointer, bytes, 0, size);
            return bytes;
        }
        finally
        {
            NativeMethods.GlobalUnlock(handle);
        }
    }

    private static string[] ReadDroppedFiles()
    {
        var drop = NativeMethods.GetClipboardData(NativeMethods.CF_HDROP);
        if (drop == IntPtr.Zero)
        {
            return [];
        }

        var count = NativeMethods.DragQueryFile(drop, 0xFFFFFFFF, null, 0);
        var files = new string[count];
        for (uint index = 0; index < count; index++)
        {
            var builder = new StringBuilder(520);
            NativeMethods.DragQueryFile(drop, index, builder, builder.Capacity);
            files[index] = builder.ToString();
        }

        return files;
    }

    private static byte[] DibToBmp(byte[] dib)
    {
        var headerSize = BitConverter.ToInt32(dib, 0);
        if (headerSize < 40 || headerSize > dib.Length)
        {
            throw new OcrException("Couldn't read that image.");
        }

        var bitCount = BitConverter.ToInt16(dib, 14);
        var palette = 0;
        if (bitCount is > 0 and <= 8)
        {
            var colors = headerSize >= 36 ? BitConverter.ToInt32(dib, 32) : 0;
            if (colors == 0)
            {
                colors = 1 << bitCount;
            }

            palette = colors * 4;
        }

        var pixelOffset = 14 + headerSize + palette;
        var fileSize = 14 + dib.Length;
        var bmp = new byte[fileSize];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(bmp, 2);
        BitConverter.GetBytes(pixelOffset).CopyTo(bmp, 10);
        System.Buffer.BlockCopy(dib, 0, bmp, 14, dib.Length);
        return bmp;
    }
}
