using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Threading;
using GrasshopperFilePreview;

static class PreviewTests
{
    static int passed;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    static void Pass(string message)
    {
        passed++;
        Console.WriteLine("PASS " + message);
    }
    static byte[] Entry(ZipArchive archive, string name)
    {
        using (var input = archive.GetEntry(name).Open())
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            return output.ToArray();
        }
    }
    static byte[] Archive(byte[] canvas, byte[] viewport)
    {
        using (var output = new MemoryStream())
        {
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                zip.CreateEntry("Document.root");
                if (canvas != null)
                    using (var entry = zip.CreateEntry("canvas.png").Open())
                        entry.Write(canvas, 0, canvas.Length);
                if (viewport != null)
                    using (var entry = zip.CreateEntry("viewport.jpg").Open())
                        entry.Write(viewport, 0, viewport.Length);
            }
            return output.ToArray();
        }
    }
    static void Equal(Bitmap expected, Bitmap actual)
    {
        Check(actual != null && expected.Size == actual.Size, "Saved image dimensions differ.");
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
                Check(expected.GetPixel(x, y) == actual.GetPixel(x, y), "Saved image pixels differ.");
    }
    public static int Run(string fixtures)
    {
        byte[] canvas, viewport;
        using (var stream = File.OpenRead(Path.Combine(fixtures, "Two bitmaps.ghz")))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            canvas = Entry(zip, "canvas.png");
            viewport = Entry(zip, "viewport.jpg");
        }
        using (var png = new MemoryStream(canvas))
        using (var jpg = new MemoryStream(viewport))
        using (var expectedCanvas = new Bitmap(png))
        using (var expectedViewport = new Bitmap(jpg))
        {
            PreviewImages images;
            using (var stream = new MemoryStream(Archive(canvas, viewport)))
                images = BitmapReader.ReadPreview(stream, CancellationToken.None);
            using (images)
            {
                Equal(expectedCanvas, images.Canvas);
                Equal(expectedViewport, images.Viewport);
            }
            Pass("GHZ preview retains both images after stream closes, including progressive JPEG");
            foreach (byte[] canvasBytes in new[] { canvas, null, new byte[] { 1 } })
                using (var stream = new MemoryStream(Archive(canvasBytes, viewport)))
                using (var thumbnail = BitmapReader.Read(stream))
                    Equal(expectedViewport, thumbnail);
            Pass("GHZ primary image reader prefers viewport with valid, missing or damaged canvas");
            foreach (byte[] viewportBytes in new[] { viewport, null, new byte[] { 1 } })
                using (var stream = new MemoryStream(Archive(canvas, viewportBytes)))
                using (var imagesRead = BitmapReader.ReadPreview(stream, CancellationToken.None))
                    Equal(expectedCanvas, imagesRead.Canvas);
            Pass("GHZ canvas survives missing or damaged viewport");
            foreach (byte[] viewportBytes in new[] { null, new byte[] { 1 } })
                using (var stream = new MemoryStream(Archive(canvas, viewportBytes)))
                using (var thumbnail = BitmapReader.Read(stream))
                    Equal(expectedCanvas, thumbnail);
            Pass("GHZ primary image reader falls back to canvas without a usable viewport");
            using (var stream = new MemoryStream(Archive(new byte[] { 1 }, viewport)))
            using (var imagesRead = BitmapReader.ReadPreview(stream, CancellationToken.None))
            {
                Check(imagesRead.Canvas == null, "Damaged canvas was accepted.");
                Equal(expectedViewport, imagesRead.Viewport);
            }
            Pass("GHZ preview preserves viewport when canvas is damaged");
        }
        foreach (byte[] invalid in new[] {
            new byte[] { 0xff, 0xd8 },
            new byte[] { 0xff, 0xd8, 0xff, 0xe0, 0xff, 0xff },
            new byte[] { 0xff, 0xd8, 0xff, 0xda, 0, 2 },
            Frame(8193, 1), Frame(5000, 5000), Frame(0, 100) })
        {
            bool rejected = false;
            using (var stream = new MemoryStream(Archive(null, invalid)))
                try { using (var images = BitmapReader.ReadPreview(stream, CancellationToken.None)) { } }
                catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Invalid or excessive JPEG dimensions were accepted.");
        }
        Pass("JPEG truncated headers, invalid segments and excessive dimensions rejected");
        Layouts();
        Themes();
        return passed;
    }
    static byte[] Frame(int width, int height)
    {
        return new byte[] { 0xff, 0xd8, 0xff, 0xc0, 0, 11, 8,
            (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0, 0xff, 0xd9 };
    }
    static Bitmap Solid(Color color, int width = 100, int height = 60)
    {
        var image = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(image)) graphics.Clear(color);
        return image;
    }
    static void Layouts()
    {
        using (var surface = new PreviewSurface())
        {
            surface.Images = new PreviewImages(Solid(Color.Blue), Solid(Color.Red));
            foreach (Size size in new[] { new Size(320, 640), new Size(800, 300), new Size(450, 1000) })
            {
                surface.Size = size;
                using (var output = new Bitmap(size.Width, size.Height))
                {
                    surface.DrawToBitmap(output, new Rectangle(Point.Empty, size));
                    int red = 0, blue = 0;
                    for (int y = 0; y < size.Height; y++)
                        for (int x = 0; x < size.Width; x++)
                        {
                            Color pixel = output.GetPixel(x, y);
                            if (pixel.ToArgb() == Color.Red.ToArgb()) red++;
                            if (pixel.ToArgb() == Color.Blue.ToArgb()) blue++;
                        }
                    Check(red > 1000 && blue > 1000, "Both saved images must be visible.");
                    var viewport = ColorBounds(output, Color.Red);
                    var canvas = ColorBounds(output, Color.Blue);
                    Check(viewport.Bottom == canvas.Top && viewport.Left == canvas.Left && viewport.Width == canvas.Width,
                        "Viewport and canvas should form one continuous vertical image.");
                    var combined = Rectangle.Union(viewport, canvas);
                    Check(surface.Region == null, "The preview must cover the host's unthemed background.");
                    Check(combined.Width == size.Width || combined.Height == size.Height,
                        "The combined image should fill the available width or height without padding.");
                    Check(Math.Abs(combined.Left - (size.Width - combined.Right)) <= 1 &&
                        Math.Abs(combined.Top - (size.Height - combined.Bottom)) <= 1,
                        "The combined image should be centered as one unit.");
                    Check(Math.Abs(viewport.Width * 0.6 - viewport.Height) < 2 &&
                        Math.Abs(canvas.Width * 0.6 - canvas.Height) < 2, "Preview images were stretched or cropped.");
                }
            }
            Pass("viewport and canvas form one centered image without gaps or cropping; preview covers the host background");
            foreach (Size size in new[] { new Size(40, 40), new Size(96, 64) })
            {
                surface.Size = size;
                using (var output = new Bitmap(size.Width, size.Height))
                {
                    surface.DrawToBitmap(output, new Rectangle(Point.Empty, size));
                    var viewport = ColorBounds(output, Color.Red);
                    var canvas = ColorBounds(output, Color.Blue);
                    Check(!viewport.IsEmpty && !canvas.IsEmpty && !viewport.IntersectsWith(canvas),
                        "Tiny preview panes must retain both images without overlap.");
                }
            }
            Pass("tiny preview panes retain both images without overlap");
            foreach (Size size in new[] { new Size(8192, 1), new Size(1, 8192) })
            {
                surface.Images = new PreviewImages(Solid(Color.Red, size.Width, size.Height), null);
                surface.Size = new Size(300, 180);
                using (var output = new Bitmap(300, 180))
                {
                    surface.DrawToBitmap(output, new Rectangle(0, 0, 300, 180));
                    Check(!ColorBounds(output, Color.Red).IsEmpty, "A very thin saved image disappeared when fitted to the pane.");
                }
            }
            Pass("very wide and tall saved images remain visible when fitted to the preview pane");
            surface.Images = new PreviewImages(Solid(Color.Blue), Solid(Color.Red));
            var replaced = surface.Images;
            surface.Images = new PreviewImages(null, Solid(Color.Red));
            Check(replaced.Canvas == null && replaced.Viewport == null, "Replacing the preview leaked its images.");
            surface.Size = new Size(300, 180);
            using (var output = new Bitmap(300, 180))
            {
                surface.DrawToBitmap(output, new Rectangle(0, 0, 300, 180));
                Check(output.GetPixel(10, 10).ToArgb() == Color.Red.ToArgb() &&
                    output.GetPixel(290, 170).ToArgb() == Color.Red.ToArgb(), "Single-image preview did not fill its pane.");
            }
            surface.Images = null;
            Check(surface.Region == null, "Status messages must restore the full preview area.");
            surface.Images = new PreviewImages(null, Solid(Color.Red));
            var closing = surface.Images;
            surface.Dispose();
            Check(closing.Viewport == null, "Closing the preview leaked the viewport image.");
            Pass("single-image preview uses full pane; replacement and closing dispose both images");
        }
    }

    static void Themes()
    {
        using (var surface = new PreviewSurface())
        {
            surface.Images = new PreviewImages(Solid(Color.Blue), Solid(Color.Red));
            surface.Size = new Size(300, 500);
            foreach (bool dark in new[] { false, true, false })
            {
                Color back = Color.White, fore = Color.Black;
                PreviewTheme.Resolve(dark, false, ref back, ref fore);
                surface.BackColor = back;
                surface.ForeColor = fore;
                using (var output = new Bitmap(300, 500))
                {
                    surface.DrawToBitmap(output, new Rectangle(0, 0, 300, 500));
                    var expected = dark ? Color.FromArgb(25, 25, 25) : Color.White;
                    Check(output.GetPixel(10, 10).ToArgb() == expected.ToArgb() &&
                        output.GetPixel(290, 490).ToArgb() == expected.ToArgb(),
                        "Preview surround did not follow the app theme.");
                    Check(!ColorBounds(output, Color.Red).IsEmpty && !ColorBounds(output, Color.Blue).IsEmpty,
                        "Theme changes altered the saved images.");
                    Check(dark ? fore.GetBrightness() > 0.8 : fore.ToArgb() == Color.Black.ToArgb(),
                        "Status text must remain readable in both themes.");
                }
            }
            Pass("white preview host follows light-to-dark-to-light changes without changing saved images");
        }
        foreach (bool dark in new[] { false, true })
        {
            Color back = Color.Navy, fore = Color.Yellow;
            PreviewTheme.Resolve(dark, false, ref back, ref fore);
            Check(back == Color.Navy && fore == Color.Yellow, "Explicit host colors were replaced.");
            PreviewTheme.Resolve(dark, true, ref back, ref fore);
            Check(back == SystemColors.Window && fore == SystemColors.WindowText,
                "High-contrast system colors must take precedence.");
        }
        Pass("preview preserves custom host colors and respects high-contrast system colors");
    }

    static Rectangle ColorBounds(Bitmap image, Color color)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).ToArgb() == color.ToArgb())
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
        return right < left ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
}
