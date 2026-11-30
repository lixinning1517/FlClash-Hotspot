using System;
using System.Drawing;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal sealed class RuleSwitchPaintTests : Control
    {
        internal void CheckReusedBuffer()
        {
            using (var toggle = new RuleSwitch())
            using (var first = new Bitmap(toggle.Width, toggle.Height))
            using (var second = new Bitmap(toggle.Width, toggle.Height))
            {
                foreach (bool enabled in new[] { true, false })
                {
                    toggle.Checked = enabled;
                    PaintOn(toggle, first, Color.Magenta);
                    PaintOn(toggle, second, Color.Lime);
                    for (int y = 0; y < first.Height; y++)
                        for (int x = 0; x < first.Width; x++)
                            if (first.GetPixel(x, y) != second.GetPixel(x, y))
                                throw new InvalidOperationException("The hotspot switch left pixels from a previous paint.");
                }
            }
        }

        private void PaintOn(Control toggle, Bitmap buffer, Color previousContent)
        {
            using (var graphics = Graphics.FromImage(buffer))
            using (var paint = new PaintEventArgs(graphics, toggle.ClientRectangle))
            {
                graphics.Clear(previousContent);
                InvokePaint(toggle, paint);
            }
        }
    }
}
