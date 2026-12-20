using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using GrasshopperFilePreview;

static class ThumbnailTests
{
    [StructLayout(LayoutKind.Sequential)]
    struct NativeBitmap
    {
        public int Type, Width, Height, WidthBytes;
        public ushort Planes, BitsPixel;
        public IntPtr Bits;
    }
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    static extern int GetObject(IntPtr handle, int size, out NativeBitmap data);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateStreamOnFileEx(string path, uint mode, uint attributes, bool create, IStream template, out IStream stream);

    public static int Run(string fixtureFolder)
    {
        int passed = 0;
        foreach (string extension in new[] { ".gh", ".ghx", ".ghz" })
        {
            IStream stream;
            SHCreateStreamOnFileEx(Path.Combine(fixtureFolder, "Embedded bitmap" + extension), 0x20, 0, false, null, out stream);
            try
            {
                var handler = new ThumbnailHandler();
                handler.Initialize(stream, 0);
                foreach (uint size in new uint[] { 16, 96, 256, 1024 })
                {
                    IntPtr bitmap;
                    uint alpha;
                    Marshal.ThrowExceptionForHR(handler.GetThumbnail(size, out bitmap, out alpha));
                    try
                    {
                        NativeBitmap data;
                        if (GetObject(bitmap, Marshal.SizeOf(typeof(NativeBitmap)), out data) == 0)
                            throw new Exception("Invalid HBITMAP.");
                        if (data.BitsPixel != 32 || data.Bits == IntPtr.Zero || alpha != 2)
                            throw new Exception("Expected a 32-bit alpha DIB section.");
                        double scale = Math.Min(1, size / 300.0);
                        if (data.Width != (int)Math.Round(300 * scale) || data.Height != (int)Math.Round(200 * scale))
                            throw new Exception("Thumbnail aspect ratio, size, or no-upscaling contract failed.");
                        if (size == 1024)
                            using (var file = File.OpenRead(Path.Combine(fixtureFolder, "Embedded bitmap" + extension)))
                            using (var expected = BitmapReader.Read(file))
                            using (var actual = Image.FromHbitmap(bitmap))
                                for (int y = 0; y < expected.Height; y++)
                                    for (int x = 0; x < expected.Width; x++)
                                        if ((expected.GetPixel(x, y).ToArgb() & 0xffffff) != (actual.GetPixel(x, y).ToArgb() & 0xffffff))
                                            throw new Exception("Native thumbnail pixel differs at " + x + "," + y + ": expected=" + expected.GetPixel(x, y).ToArgb().ToString("X8") + " actual=" + actual.GetPixel(x, y).ToArgb().ToString("X8"));
                    }
                    finally { DeleteObject(bitmap); }
                    Console.WriteLine("PASS native thumbnail " + extension + " size " + size);
                    passed++;
                }
                IntPtr invalid;
                uint invalidAlpha;
                if (handler.GetThumbnail(0, out invalid, out invalidAlpha) >= 0 || invalid != IntPtr.Zero)
                    throw new Exception("Zero size must fail.");
                Console.WriteLine("PASS zero thumbnail size rejected " + extension);
                passed++;
            }
            finally { Marshal.ReleaseComObject(stream); }
            SHCreateStreamOnFileEx(Path.Combine(fixtureFolder, "No bitmap" + extension), 0x20, 0, false, null, out stream);
            try
            {
                var handler = new ThumbnailHandler();
                handler.Initialize(stream, 0);
                IntPtr bitmap;
                uint alpha;
                if (handler.GetThumbnail(256, out bitmap, out alpha) >= 0 || bitmap != IntPtr.Zero || alpha != 0)
                    throw new Exception("Missing bitmap must fail without returning a handle.");
                Console.WriteLine("PASS missing thumbnail falls back to icon " + extension);
                passed++;
            }
            finally { Marshal.ReleaseComObject(stream); }
        }
        CheckAlpha();
        Console.WriteLine("PASS native premultiplied alpha and top-down orientation");
        string twoImages = Path.Combine(fixtureFolder, "Two bitmaps.ghz");
        passed += CheckStacked(twoImages);
        passed += CheckFallback(twoImages);
        foreach (float dpi in new float[] { 72, 144 })
        {
            CheckDpi(dpi);
            Console.WriteLine("PASS native thumbnail fills its pixel bounds at " + dpi + " DPI");
        }
        return passed + 3;
    }

    static void CheckDpi(float dpi)
    {
        string file = Path.Combine(Path.GetTempPath(), "GrasshopperFilePreview-" + Guid.NewGuid().ToString("N") + ".ghx");
        try
        {
            using (var expected = new Bitmap(225, 150))
            using (var png = new MemoryStream())
            {
                expected.SetResolution(dpi, dpi);
                for (int y = 0; y < expected.Height; y++)
                    for (int x = 0; x < expected.Width; x++)
                        expected.SetPixel(x, y, Color.FromArgb(x, y, (x + y) % 256));
                expected.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                File.WriteAllText(file, "<Archive><chunks><chunk name='Thumbnail'><item name='Thumbnail'><bitmap>" +
                    Convert.ToBase64String(png.ToArray()) + "</bitmap></item></chunk></chunks></Archive>");
                IStream stream;
                SHCreateStreamOnFileEx(file, 0x20, 0, false, null, out stream);
                IntPtr bitmap = IntPtr.Zero;
                try
                {
                    var handler = new ThumbnailHandler();
                    handler.Initialize(stream, 0);
                    uint alpha;
                    Marshal.ThrowExceptionForHR(handler.GetThumbnail(256, out bitmap, out alpha));
                    using (var actual = Image.FromHbitmap(bitmap))
                    {
                        if (actual.Size != expected.Size)
                            throw new Exception("DPI changed the thumbnail pixel dimensions.");
                        for (int y = 0; y < expected.Height; y++)
                            for (int x = 0; x < expected.Width; x++)
                                if (actual.GetPixel(x, y).ToArgb() != expected.GetPixel(x, y).ToArgb())
                                    throw new Exception("Thumbnail shrank, clipped, or changed pixels at " + dpi + " DPI: " + x + "," + y);
                    }
                }
                finally
                {
                    if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                    Marshal.ReleaseComObject(stream);
                }
            }
        }
        finally { File.Delete(file); }
    }

    static Bitmap ReadThumbnail(string path, uint size)
    {
        IStream stream;
        SHCreateStreamOnFileEx(path, 0x20, 0, false, null, out stream);
        IntPtr bitmap = IntPtr.Zero;
        try
        {
            var handler = new ThumbnailHandler();
            handler.Initialize(stream, 0);
            uint alpha;
            Marshal.ThrowExceptionForHR(handler.GetThumbnail(size, out bitmap, out alpha));
            return Image.FromHbitmap(bitmap);
        }
        finally
        {
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            Marshal.ReleaseComObject(stream);
        }
    }

    static int CheckStacked(string path)
    {
        int passed = 0;
        using (var file = File.OpenRead(path))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
        using (var jpg = zip.GetEntry("viewport.jpg").Open())
        using (var png = zip.GetEntry("canvas.png").Open())
        using (var viewport = new Bitmap(jpg))
        using (var canvas = new Bitmap(png))
            foreach (uint size in new uint[] { 3, 16, 96, 256, 1024, uint.MaxValue })
            {
                using (var actual = ReadThumbnail(path, size))
                {
                    if (actual.Width > size || actual.Height > size || actual.Height <= actual.Width || actual.Height > 1024)
                        throw new Exception("Stacked thumbnail must fit within the requested size and contain both landscape images vertically.");
                    if (size >= 1024)
                    {
                        if (actual.Width != viewport.Width || actual.Height != viewport.Height + 2 + canvas.Height)
                            throw new Exception("Stacked thumbnail dimensions differ.");
                        EqualPixels(viewport, actual, 0);
                        EqualPixels(canvas, actual, viewport.Height + 2);
                    }
                }
                Console.WriteLine("PASS GHZ thumbnail stacks viewport above canvas at size " + size);
                passed++;
            }
        return passed;
    }

    static void EqualPixels(Bitmap expected, Bitmap actual, int offsetY)
    {
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
                if ((expected.GetPixel(x, y).ToArgb() & 0xffffff) != (actual.GetPixel(x, y + offsetY).ToArgb() & 0xffffff))
                    throw new Exception("Saved image pixels differ at " + x + "," + y);
    }

    static int CheckFallback(string fixture)
    {
        int passed = 0;
        string temporary = Path.Combine(Path.GetTempPath(), "GrasshopperFilePreview-" + Guid.NewGuid().ToString("N") + ".ghz");
        try
        {
            using (var file = File.OpenRead(fixture))
            using (var source = new ZipArchive(file, ZipArchiveMode.Read))
                foreach (string valid in new[] { "canvas.png", "viewport.jpg" })
                    foreach (bool damaged in new[] { false, true })
                    {
                        using (var output = File.Create(temporary))
                        using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
                        {
                            using (var input = source.GetEntry(valid).Open())
                            using (var entry = zip.CreateEntry(valid).Open())
                                input.CopyTo(entry);
                            if (damaged)
                                using (var entry = zip.CreateEntry(valid == "canvas.png" ? "viewport.jpg" : "canvas.png").Open())
                                    entry.WriteByte(1);
                        }
                        using (var input = source.GetEntry(valid).Open())
                        using (var expected = new Bitmap(input))
                        using (var actual = ReadThumbnail(temporary, 1024))
                        {
                            if (actual.Size != expected.Size)
                                throw new Exception("The remaining image must fill the thumbnail without an empty slot.");
                            EqualPixels(expected, actual, 0);
                        }
                        Console.WriteLine("PASS GHZ thumbnail uses " + valid + " when the other image is " + (damaged ? "damaged" : "missing"));
                        passed++;
                    }
        }
        finally { File.Delete(temporary); }
        return passed;
    }

    static void CheckAlpha()
    {
        string file = Path.Combine(Path.GetTempPath(), "GrasshopperFilePreview-" + Guid.NewGuid().ToString("N") + ".ghx");
        try
        {
            using (var image = new Bitmap(2, 2))
            using (var png = new MemoryStream())
            {
                image.SetPixel(0, 0, Color.FromArgb(128, 200, 100, 50));
                image.SetPixel(1, 0, Color.Transparent);
                image.SetPixel(0, 1, Color.Red);
                image.SetPixel(1, 1, Color.Blue);
                image.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                File.WriteAllText(file, "<Archive><chunks><chunk name='Thumbnail'><item name='Thumbnail'><bitmap>" +
                    Convert.ToBase64String(png.ToArray()) + "</bitmap></item></chunk></chunks></Archive>");
            }
            IStream stream;
            SHCreateStreamOnFileEx(file, 0x20, 0, false, null, out stream);
            try
            {
                var handler = new ThumbnailHandler();
                handler.Initialize(stream, 0);
                IntPtr bitmap;
                uint alpha;
                Marshal.ThrowExceptionForHR(handler.GetThumbnail(256, out bitmap, out alpha));
                try
                {
                    NativeBitmap data;
                    if (GetObject(bitmap, Marshal.SizeOf(typeof(NativeBitmap)), out data) == 0 || data.Width != 2 || data.Height != 2 || alpha != 2)
                        throw new Exception("Unexpected alpha bitmap layout.");
                    var pixels = new byte[16];
                    Marshal.Copy(data.Bits, pixels, 0, pixels.Length);
                    byte[] expected = { 25, 50, 100, 128, 0, 0, 0, 0, 0, 0, 255, 255, 255, 0, 0, 255 };
                    for (int i = 0; i < pixels.Length; i++)
                        if (Math.Abs(pixels[i] - expected[i]) > 1)
                            throw new Exception("Premultiplied BGRA/orientation mismatch at byte " + i);
                }
                finally { DeleteObject(bitmap); }
            }
            finally { Marshal.ReleaseComObject(stream); }
        }
        finally { File.Delete(file); }
    }
}
