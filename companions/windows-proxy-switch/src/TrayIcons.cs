using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ProxySwitch
{
    internal static class TrayIcons
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);

        internal static Icon Create(bool? enabled)
        {
            Color fill = Color.FromArgb(166, 99, 10);
            if (enabled.HasValue)
                fill = enabled.Value ? Color.FromArgb(13, 121, 83) : Color.FromArgb(90, 101, 113);

            using (var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var background = new SolidBrush(fill))
                using (var outline = new Pen(Color.FromArgb(192, Color.White), 1.5f))
                using (var mark = new Pen(Color.White, 3.8f))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.FillEllipse(background, 2, 2, 28, 28);
                    graphics.DrawEllipse(outline, 2, 2, 28, 28);
                    mark.StartCap = LineCap.Round;
                    mark.EndCap = LineCap.Round;
                    mark.LineJoin = LineJoin.Round;
                    if (enabled == true)
                    {
                        graphics.DrawLines(mark, new[]
                        {
                            new Point(8, 16), new Point(13, 21), new Point(24, 10)
                        });
                    }
                    else if (enabled == false)
                    {
                        graphics.DrawLine(mark, 9, 16, 23, 16);
                    }
                    else
                    {
                        using (var hook = new GraphicsPath())
                        {
                            hook.AddBezier(11, 12, 11, 6, 22, 6, 22, 12);
                            hook.AddBezier(22, 12, 22, 15, 16, 15, 16, 18);
                            graphics.DrawPath(mark, hook);
                        }
                        graphics.FillEllipse(Brushes.White, 14, 21, 4, 4);
                    }
                }

                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (var borrowed = Icon.FromHandle(handle))
                        return (Icon)borrowed.Clone();
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }
    }
}
