using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GrasshopperFilePreview
{
    // Owns the decoded images until they are handed to a preview or thumbnail.
    public sealed class PreviewImages : IDisposable
    {
        public Bitmap Canvas { get; private set; }
        public Bitmap Viewport { get; private set; }
        internal Bitmap Primary { get { return Viewport ?? Canvas; } }
        internal bool HasBoth { get { return Viewport != null && Canvas != null; } }

        public PreviewImages(Bitmap canvas, Bitmap viewport)
        {
            Canvas = canvas;
            Viewport = viewport;
        }

        internal Bitmap TakePrimary()
        {
            Bitmap result = Primary;
            Viewport = null;
            if (ReferenceEquals(Canvas, result))
                Canvas = null;
            return result;
        }

        internal static void Draw(Graphics graphics, Bitmap image, Rectangle bounds)
        {
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            graphics.InterpolationMode = bounds.Size == image.Size
                ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                graphics.DrawImage(image, bounds, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        public void Dispose()
        {
            if (Canvas != null)
                Canvas.Dispose();
            if (Viewport != null && !ReferenceEquals(Viewport, Canvas))
                Viewport.Dispose();
            Canvas = null;
            Viewport = null;
        }
    }
}
