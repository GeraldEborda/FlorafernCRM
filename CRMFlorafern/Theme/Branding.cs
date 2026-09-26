using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace CRMFlorafern.Theme
{
    /// <summary>
    /// The Florafern lotus logo, embedded in the app (no image files to add to the project).
    /// Use it everywhere:  Branding.LogoAt(48)  or  Branding.AppIcon.
    /// Place in: CRMFlorafern.winforms/Theme/Branding.cs
    /// </summary>
    public static class Branding
    {
        private static Bitmap? _logo;
        private static Icon? _icon;

        /// <summary>Original-size logo with a transparent background.</summary>
        public static Bitmap Logo => _logo ??= Decode();

        /// <summary>A crisp square copy of the logo at the requested size (transparent background).</summary>
        public static Bitmap LogoAt(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);

            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(Logo, new Rectangle(0, 0, size, size));

            return bmp;
        }

        /// <summary>Window / taskbar icon: the lotus on a white disc so it reads on any theme.</summary>
        public static Icon AppIcon => _icon ??= CreateIcon();

        private static Bitmap Decode()
        {
            byte[] bytes = Convert.FromBase64String(LogoBase64);

            using var ms = new MemoryStream(bytes);
            using var image = Image.FromStream(ms);

            return new Bitmap(image);   // detach from the stream
        }

        private static Icon CreateIcon()
        {
            using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);

            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                using (var white = new SolidBrush(Color.White))
                    g.FillEllipse(white, 1, 1, 61, 61);

                g.DrawImage(Logo, new Rectangle(0, 0, 64, 64));
            }

            IntPtr handle = bmp.GetHicon();

            try
            {
                using var temp = Icon.FromHandle(handle);
                return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        // 192x192 transparent PNG, base64 encoded.
        private const string LogoBase64 =
            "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";
    }
}