using System;
using System.Drawing;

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
