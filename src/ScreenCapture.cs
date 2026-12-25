using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ScreenTranslate
{
    static class ScreenCapture
    {
        public const int BytesPerPixel = 4;

        public static Bitmap Grab(Rectangle area)
        {
            var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(bitmap))
                g.CopyFromScreen(area.Location, Point.Empty, area.Size);
            return bitmap;
        }

        /// The pixels of one part of the bitmap as ARGB numbers, row by row.
        public static int[] ReadPixels(Bitmap bitmap, Rectangle part)
        {
            part.Intersect(new Rectangle(Point.Empty, bitmap.Size));
            if (part.Width <= 0 || part.Height <= 0) return new int[0];
            var pixels = new int[part.Width * part.Height];
            BitmapData data = bitmap.LockBits(part, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int row = 0; row < part.Height; row++)
                    Marshal.Copy(data.Scan0 + row * data.Stride, pixels, row * part.Width, part.Width);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return pixels;
        }

        /// The whole bitmap as BGRA bytes without row padding.
        public static byte[] ReadBytes(Bitmap bitmap)
        {
            var bytes = new byte[bitmap.Width * bitmap.Height * BytesPerPixel];
            BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int rowBytes = bitmap.Width * BytesPerPixel;
                for (int row = 0; row < bitmap.Height; row++)
                    Marshal.Copy(data.Scan0 + row * data.Stride, bytes, row * rowBytes, rowBytes);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bytes;
        }
    }
}
