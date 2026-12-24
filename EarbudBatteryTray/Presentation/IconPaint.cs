// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Drawing.Color;
using Font = System.Drawing.Font;
using Pen = System.Drawing.Pen;
using SolidBrush = System.Drawing.SolidBrush;

namespace EarbudBatteryTray.Presentation
{
    // The tray (Shell_NotifyIcon) only accepts an icon bitmap, never text — so
    // the taskbar "number" is rendered INTO the 16x16 icon itself: white digits
    // with a black halo stay legible on light and dark taskbars alike.
    internal static class IconPaint
    {
        public static Icon Build(int pct, bool number, bool charging = false)
        {
            using var bmp = Draw(pct, number, charging);
            IntPtr h = bmp.GetHicon();
            try
            {
                using var tmp = Icon.FromHandle(h);
                return (Icon)tmp.Clone();
            }
            finally { DestroyIcon(h); }
        }

        public static ImageSource BuildWpf(int pct, bool number, bool charging = false)
        {
            using var bmp = Draw(pct, number, charging);
            IntPtr h = bmp.GetHicon();
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { DestroyIcon(h); }
        }

        private static Bitmap Draw(int pct, bool number, bool charging)
        {
            var bmp = new Bitmap(16, 16);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.Transparent);
            if (!number || pct < 0) { DrawOutline(g, pct, charging); return bmp; }
            if (charging) DrawBolt(g);

            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            string txt = pct.ToString();
            float size = txt.Length >= 3 ? 8f : 11f;
            using var font = new Font("Segoe UI", size, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var rect = new RectangleF(0, txt.Length >= 3 ? 1.5f : 0, 16, 16);
            using (var halo = new SolidBrush(Color.FromArgb(210, 0, 0, 0)))
            {
                int[] ox = { -1, 1, 0, 0 };
                int[] oy = { 0, 0, -1, 1 };
                for (int i = 0; i < 4; i++)
                    g.DrawString(txt, font, halo, new RectangleF(rect.X + ox[i], rect.Y + oy[i], rect.Width, rect.Height), sf);
            }
            Color fill = pct <= 20 ? Color.FromArgb(0xFF, 0x5A, 0x5A) : Color.White;
            using var fb = new SolidBrush(fill);
            g.DrawString(txt, font, fb, rect, sf);
            return bmp;
        }

        private static void DrawOutline(Graphics g, int pct, bool charging)
        {
            if (charging) DrawBolt(g);
            g.SmoothingMode = SmoothingMode.None;
            using var pen = new Pen(Color.FromArgb(225, 245, 250), 1);
            g.DrawRectangle(pen, 1, 3, 11, 10);
            g.FillRectangle(pen.Brush, 13, 6, 2, 4);
            if (pct > 0)
            {
                // tier colors mirror the window cards (green/amber/red)
                Color fill = pct <= 20 ? Color.FromArgb(0xE0, 0x20, 0x20)
                    : pct < 60 ? Color.FromArgb(0xF5, 0xC4, 0x51)
                    : Color.FromArgb(0x35, 0xC0, 0x60);
                int w = Math.Max(1, (int)Math.Round(9 * Math.Min(pct, 100) / 100.0));
                using var fb = new SolidBrush(fill);
                g.FillRectangle(fb, 3, 5, w, 6);
            }
        }

        // Tiny yellow charge bolt, top-right corner — same signal the vendor
        // tools use on their tray badge.
        private static void DrawBolt(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] pts =
            {
                new(12.0f, 0.0f), new(9.4f, 3.6f), new(11.0f, 3.6f),
                new(10.2f, 7.0f), new(12.6f, 2.9f), new(11.1f, 2.9f),
            };
            using var fill = new SolidBrush(Color.FromArgb(0xFF, 0xD3, 0x4E));
            using var edge = new Pen(Color.FromArgb(210, 30, 25, 0), 1);
            g.FillPolygon(fill, pts);
            g.DrawPolygon(edge, pts);
            g.SmoothingMode = SmoothingMode.None;
        }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);
    }
}
