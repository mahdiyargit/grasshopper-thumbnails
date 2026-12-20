using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Threading;

namespace GrasshopperFilePreview
{
    // Reads saved images; never loads Rhino/Grasshopper or executes a definition.
    public static class BitmapReader
    {
        public const int MaxArchive = 256 * 1024 * 1024;
        public const int MaxImage = 16 * 1024 * 1024;
        static readonly byte[] Marker = CreateMarker();
        static readonly int[] Prefix = CreatePrefix();

        static byte[] CreateMarker()
        {
            using (var s = new MemoryStream())
            using (var w = new BinaryWriter(s))
            {
                w.Write("Thumbnail");
                w.Write(-1);
                w.Write(1);
                w.Write(0);
                w.Write("Thumbnail");
                w.Write(-1);
                w.Write(37); // GH drawing bitmap
                return s.ToArray();
            }
        }
        static int[] CreatePrefix()
        {
            var p = new int[Marker.Length];
            for (int i = 1, j = 0; i < Marker.Length; i++)
            {
                while (j > 0 && Marker[i] != Marker[j])
                    j = p[j - 1];
                if (Marker[i] == Marker[j])
                    j++;
                p[i] = j;
            }
            return p;
        }
        public static Bitmap Read(Stream source)
        {
            return Read(source, CancellationToken.None);
        }

        public static Bitmap Read(Stream source, CancellationToken cancellation)
        {
            using (var images = ReadImages(source, cancellation, false))
                return images.TakePrimary();
        }

        public static PreviewImages ReadPreview(Stream source, CancellationToken cancellation)
        {
            return ReadImages(source, cancellation, true);
        }

        static PreviewImages ReadImages(Stream source, CancellationToken cancellation, bool includeCanvas)
        {
            if (source == null)
                throw new ArgumentNullException("source");
            cancellation.ThrowIfCancellationRequested();
            if (!source.CanRead)
                throw new ArgumentException("A readable stream is required.");
            if (!source.CanSeek)
                throw new ArgumentException("A seekable stream is required.");
            if (source.Length > MaxArchive)
                throw new InvalidDataException("File exceeds the 256 MB preview limit.");
            source.Position = 0;
            int a = source.ReadByte(), b = source.ReadByte(), c = source.ReadByte(), d = source.ReadByte();
            source.Position = 0;
            bool xml = a == '<' || a == 0xef && b == 0xbb || a == 0xff && b == 0xfe ||
                a == 0xfe && b == 0xff || a == 0 && b == '<' || a == ' ' || a == '\r' || a == '\n' || a == '\t';
            byte[] bytes;
            if (a == 'P' && b == 'K' && (c == 3 && d == 4 || c == 5 && d == 6))
                return ReadZip(source, cancellation, includeCanvas);
            else if (xml)
            {
                try
                {
                    bytes = ReadXml(source, cancellation);
                }
                catch (XmlException) { source.Position = 0; bytes = ReadBinary(source, cancellation); }
            }
            else
                bytes = ReadBinary(source, cancellation);
            cancellation.ThrowIfCancellationRequested();
            return new PreviewImages(bytes == null ? null : Decode(bytes, false), null);
        }
        static Bitmap Decode(byte[] bytes, bool jpeg)
        {
            long w, h;
            if (jpeg)
            {
                Size size = JpegSize(bytes);
                w = size.Width;
                h = size.Height;
            }
            else
            {
                byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 };
                if (bytes.Length < 33)
                    throw new InvalidDataException("The embedded bitmap is incomplete.");
                for (int i = 0; i < signature.Length; i++)
                    if (bytes[i] != signature[i])
                        throw new InvalidDataException("The embedded bitmap is not a supported PNG image.");
                w = Dimension(bytes, 16);
                h = Dimension(bytes, 20);
            }
            if (w < 1 || h < 1 || w > 8192 || h > 8192 || w * h > 16000000)
                throw new InvalidDataException("Embedded bitmap dimensions exceed the preview limit.");
            using (var s = new MemoryStream(bytes, false))
            using (var img = Image.FromStream(s, false, true))
            {
                if (img.Width != w || img.Height != h)
                    throw new InvalidDataException("Embedded bitmap dimensions do not match its header.");
                // Copy pixels directly: drawing into a new Bitmap rounds translucent
                // canvas pixels through premultiplied alpha, darkening their RGB values.
                return ((Bitmap)img).Clone(new Rectangle(0, 0, img.Width, img.Height),
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            }
        }
        static Size JpegSize(byte[] bytes)
        {
            // Inspect frame dimensions before asking GDI+ to allocate a decoded image.
            if (bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xd8)
                for (int p = 2; p < bytes.Length;)
                {
                    if (bytes[p++] != 0xff)
                        break;
                    while (p < bytes.Length && bytes[p] == 0xff)
                        p++;
                    if (p >= bytes.Length)
                        break;
                    int marker = bytes[p++];
                    if (marker == 0x01 || marker >= 0xd0 && marker <= 0xd7)
                        continue;
                    if (marker == 0 || marker == 0xd8 || marker == 0xd9 || marker == 0xda || p + 2 > bytes.Length)
                        break;
                    int length = bytes[p] * 256 + bytes[p + 1];
                    if (length < 2 || p + length > bytes.Length)
                        break;
                    if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc)
                    {
                        if (length < 8 || length != 8 + 3 * bytes[p + 7])
                            break;
                        return new Size(bytes[p + 5] * 256 + bytes[p + 6], bytes[p + 3] * 256 + bytes[p + 4]);
                    }
                    p += length;
                }
            throw new InvalidDataException("The embedded viewport is not a supported JPEG image.");
        }
        static long Dimension(byte[] bytes, int start)
        {
            long n = 0;
            for (int i = start; i < start + 4; i++)
                n = n * 256 + bytes[i];
            return n;
        }
        static PreviewImages ReadZip(Stream source, CancellationToken cancellation, bool includeCanvas)
        {
            // Read only GH2's two saved images, without unpacking the document or
            // extracting anything onto disk. One damaged image can use the other.
            using (var bounded = new ZipReadStream(source, cancellation))
            using (var archive = new ZipArchive(bounded, ZipArchiveMode.Read, true))
            {
                if (archive.Entries.Count > 4096)
                    throw new InvalidDataException("Too many entries in the Grasshopper archive.");
                Bitmap canvas = null, viewport = null;
                try
                {
                    Exception error = null;
                    viewport = ReadZipImage(archive, bounded, "viewport.jpg", cancellation, ref error);
                    if (includeCanvas || viewport == null)
                        canvas = ReadZipImage(archive, bounded, "canvas.png", cancellation, ref error);
                    cancellation.ThrowIfCancellationRequested();
                    if (canvas == null && viewport == null && error != null)
                        throw new InvalidDataException("Could not read the embedded images.", error);
                    return new PreviewImages(canvas, viewport);
                }
                catch
                {
                    if (canvas != null) canvas.Dispose();
                    if (viewport != null) viewport.Dispose();
                    throw;
                }
            }
        }
        static Bitmap ReadZipImage(ZipArchive archive, ZipReadStream bounded, string name,
            CancellationToken cancellation, ref Exception error)
        {
            try
            {
                var entry = archive.GetEntry(name);
                if (entry == null)
                    return null;
                if (entry.Length <= 0 || entry.Length > MaxImage || entry.CompressedLength > MaxImage + 65536)
                    throw new InvalidDataException("Invalid embedded bitmap length.");
                bounded.Remaining = MaxImage + 131072; // Image data plus its local ZIP header.
                using (var input = entry.Open())
                {
                    byte[] bytes = ReadExactly(input, (int)entry.Length, cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (input.ReadByte() != -1)
                        throw new InvalidDataException("Embedded bitmap exceeds its declared length.");
                    return Decode(bytes, name == "viewport.jpg");
                }
            }
            catch (InvalidDataException e) { error = e; }
            catch (ArgumentException e) { error = e; }
            catch (System.Runtime.InteropServices.ExternalException e) { error = e; }
            return null;
        }

        // Bound metadata reads before ZipArchive allocates its entry collection.
        // Seeking over document data does not consume the budget. The source stays open.
        sealed class ZipReadStream : Stream
        {
            readonly Stream source;
            readonly CancellationToken cancellation;
            public long Remaining = 4 * 1024 * 1024;
            public ZipReadStream(Stream source, CancellationToken cancellation)
            {
                this.source = source;
                this.cancellation = cancellation;
            }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { return source.Length; } }
            public override long Position { get { return source.Position; } set { source.Position = value; } }
            public override long Seek(long offset, SeekOrigin origin) { return source.Seek(offset, origin); }
            public override int Read(byte[] buffer, int offset, int count)
            {
                cancellation.ThrowIfCancellationRequested();
                if (count > Remaining)
                    throw new InvalidDataException("ZIP data exceeds the preview read limit.");
                int read = source.Read(buffer, offset, count);
                Remaining -= read;
                return read;
            }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
        static byte[] ReadXml(Stream source, CancellationToken cancellation)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxArchive,
                CloseInput = false
            };
            using (var reader = XmlReader.Create(source, settings))
            {
                if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "Archive")
                    throw new InvalidDataException("This is not a Grasshopper XML archive.");
                while (reader.Read())
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (reader.NodeType != XmlNodeType.Element || reader.Depth != 2 || reader.Name != "chunk" ||
                        reader.GetAttribute("name") != "Thumbnail")
                        continue;
                    using (var section = reader.ReadSubtree())
                    {
                        while (section.Read())
                        {
                            cancellation.ThrowIfCancellationRequested();
                            if (section.NodeType != XmlNodeType.Element || section.Name != "item" ||
                                section.GetAttribute("name") != "Thumbnail")
                                continue;
                            if (!section.ReadToDescendant("bitmap"))
                                return null;
                            using (var output = new MemoryStream())
                            {
                                var buffer = new byte[8192];
                                int n;
                                while ((n = section.ReadElementContentAsBase64(buffer, 0, buffer.Length)) > 0)
                                {
                                    cancellation.ThrowIfCancellationRequested();
                                    if (output.Length + n > MaxImage)
                                        throw new InvalidDataException("Embedded bitmap is too large.");
                                    output.Write(buffer, 0, n);
                                }
                                return output.ToArray();
                            }
                        }
                    }
                }
                return null;
            }
        }
        static byte[] ReadBinary(Stream source, CancellationToken cancellation)
        {
            // A streaming KMP search keeps memory bounded, crosses read boundaries, and allows
            // other archive chunks after Thumbnail. This is a bounded GH1 thumbnail scanner,
            // not a general structural validator for the Grasshopper archive format.
            using (var inflate = new DeflateStream(source, CompressionMode.Decompress, true))
            using (var input = new BufferedStream(inflate, 65536))
            {
                int match = 0, total = 0, value;
                while ((value = input.ReadByte()) >= 0)
                {
                    if (++total > MaxArchive)
                        throw new InvalidDataException("Expanded archive exceeds the 256 MB preview limit.");
                    if ((total & 4095) == 0)
                        cancellation.ThrowIfCancellationRequested();
                    while (match > 0 && value != Marker[match])
                        match = Prefix[match - 1];
                    if (value == Marker[match])
                        match++;
                    if (match != Marker.Length)
                        continue;
                    var lengthBytes = ReadExactly(input, 4, cancellation);
                    int length = BitConverter.ToInt32(lengthBytes, 0);
                    if (length <= 0 || length > MaxImage || (long)total + 4 + length > MaxArchive)
                        throw new InvalidDataException("Invalid embedded bitmap length.");
                    return ReadExactly(input, length, cancellation);
                }
                return null;
            }
        }
        static byte[] ReadExactly(Stream stream, int length, CancellationToken cancellation)
        {
            var bytes = new byte[length];
            for (int offset = 0; offset < length;)
            {
                cancellation.ThrowIfCancellationRequested();
                int n = stream.Read(bytes, offset, Math.Min(65536, length - offset));
                if (n == 0)
                    throw new InvalidDataException("The embedded bitmap is truncated.");
                offset += n;
            }
            return bytes;
        }
    }
}
