using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace GrasshopperFilePreview
{
    public sealed class PreviewSurface : Control
    {
        PreviewImages images;
        public string Caption = "Loading embedded bitmap...";

        // Ownership transfers to the surface; replacement or closing disposes both images.
        public PreviewImages Images
        {
            get { return images; }
            set
            {
                if (ReferenceEquals(images, value))
                    return;
                if (images != null)
                    images.Dispose();
                images = value;
                if (images == null || images.Viewport == null)
                    AccessibleName = "Grasshopper embedded bitmap preview";
                else
                    AccessibleName = images.HasBoth ? "Rhino viewport and Grasshopper canvas preview" : "Rhino viewport preview";
                Invalidate();
            }
        }

        public PreviewSurface()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(75, 75, 75);
            Font = SystemFonts.MessageBoxFont;
            AccessibleName = "Grasshopper embedded bitmap preview";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (images == null || images.Primary == null)
            {
                var bounds = ClientRectangle;
                bounds.Inflate(-16, -16);
                TextRenderer.DrawText(e.Graphics, Caption, Font, bounds, ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            Rectangle first, second;
            GetImageBounds(out first, out second);
            DrawPicture(e.Graphics, images.Primary, first);
            if (!second.IsEmpty)
                DrawPicture(e.Graphics, images.Canvas, second);
        }
        void GetImageBounds(out Rectangle first, out Rectangle second)
        {
            first = second = Rectangle.Empty;
            if (!images.HasBoth)
            {
                first = FitPicture(images.Primary, ClientRectangle);
                return;
            }
            // Fit the complete stack as one image, with a shared width and no
            // border or gap. Draw directly to avoid allocating another bitmap.
            var area = ClientRectangle;
            if (area.Width < 1 || area.Height < 2)
                return;
            double firstRatio = (double)images.Viewport.Height / images.Viewport.Width;
            double secondRatio = (double)images.Canvas.Height / images.Canvas.Width;
            double width = Math.Min(area.Width, area.Height / (firstRatio + secondRatio));
            int imageWidth = Math.Max(1, (int)width);
            int totalHeight = Math.Min(area.Height, Math.Max(2, (int)(width * (firstRatio + secondRatio))));
            int firstHeight = Math.Max(1, Math.Min(totalHeight - 1, (int)(width * firstRatio)));
            int x = area.X + (area.Width - imageWidth) / 2;
            int y = area.Y + (area.Height - totalHeight) / 2;
            first = new Rectangle(x, y, imageWidth, firstHeight);
            second = new Rectangle(x, first.Bottom, imageWidth, totalHeight - firstHeight);
        }
        static Rectangle FitPicture(Bitmap picture, Rectangle area)
        {
            if (area.Width < 1 || area.Height < 1)
                return Rectangle.Empty;
            double scale = Math.Min((double)area.Width / picture.Width, (double)area.Height / picture.Height);
            int w = Math.Max(1, (int)(picture.Width * scale));
            int h = Math.Max(1, (int)(picture.Height * scale));
            return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }
        static void DrawPicture(Graphics graphics, Bitmap picture, Rectangle bounds)
        {
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            graphics.InterpolationMode = bounds.Size == picture.Size ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                graphics.DrawImage(picture, bounds, 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, attributes);
            }
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && images != null)
            {
                images.Dispose();
                images = null;
            }
            base.Dispose(disposing);
        }
    }
}
