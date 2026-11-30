using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal sealed class ProxyStatusPanel : Panel
    {
        private readonly Font headlineFont = new Font("Microsoft YaHei UI", 26f, FontStyle.Bold);
        private readonly Font endpointFont = new Font("Consolas", 11.5f);
        private readonly Label caption = WindowStyle.Label("Windows 手动代理", Color.White);
        private readonly Label headline = WindowStyle.Label("", Color.White);
        private readonly TextBox endpoint = new TextBox();
        private readonly ToolTip tip = new ToolTip();
        private bool? enabled;
        private Color surface;
        private Color accent;

        internal ProxyStatusPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Fill;
            Height = 146;
            Margin = new Padding(0, 0, 0, 14);
            headline.Font = headlineFont;
            endpoint.ReadOnly = true;
            endpoint.BorderStyle = BorderStyle.None;
            endpoint.AccessibleName = "代理服务器地址";
            endpoint.Font = endpointFont;
            Controls.AddRange(new Control[] { caption, headline, endpoint });
            SetState(null, String.Empty);
        }

        internal void SetState(bool? value, string server)
        {
            enabled = value;
            surface = WindowStyle.Contrast ? SystemColors.Window :
                value == true ? Color.FromArgb(18, 58, 51) : Color.FromArgb(45, 58, 66);
            accent = WindowStyle.Contrast ? SystemColors.WindowText :
                value == true ? Color.FromArgb(142, 238, 201) : Color.FromArgb(192, 213, 223);
            headline.BackColor = caption.BackColor = endpoint.BackColor = surface;
            headline.ForeColor = WindowStyle.Contrast ? SystemColors.WindowText : Color.White;
            caption.ForeColor = endpoint.ForeColor = accent;
            headline.Text = !value.HasValue ? "状态未知" : value.Value ? "已开启" : "已关闭";
            string address = String.IsNullOrWhiteSpace(server) ? value.HasValue ? "尚未设置代理地址" : "未读取代理地址" : server;
            if (endpoint.Text != address)
            {
                endpoint.Text = address;
                endpoint.SelectionStart = 0;
                tip.SetToolTip(endpoint, address);
            }
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (caption == null || Height < 1) return;
            float s = Height / 146f;
            int x = (int)(23 * s);
            caption.Location = new Point(x, (int)(18 * s));
            headline.Location = new Point(x - (int)(2 * s), (int)(39 * s));
            endpoint.SetBounds(x, (int)(106 * s), Math.Max(40, Width - (int)(190 * s)), endpoint.PreferredHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? WindowStyle.Canvas : Parent.BackColor);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / 146f;
            using (var path = WindowStyle.Rounded(new RectangleF(1, 1, Width-2, Height-2), 15*s))
            using (var fill = new SolidBrush(surface))
            using (var border = new Pen(WindowStyle.Contrast ? SystemColors.WindowText : surface))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
                var state = g.Save();
                g.SetClip(path);
                g.TranslateTransform(Width - 146 * s, 0);
                g.ScaleTransform(s, s);
                DrawConnection(g);
                g.Restore(state);
            }
        }

        private void DrawConnection(Graphics g)
        {
            using (var ring = new Pen(Color.FromArgb(32, accent), 1f))
            using (var wire = new Pen(accent, 2.1f))
            using (var face = new SolidBrush(surface))
            using (var light = new SolidBrush(accent))
            {
                foreach (int r in new int[] { 28, 49, 70, 91 })
                    g.DrawEllipse(ring, 77-r, 74-r, 2*r, 2*r);
                wire.StartCap = wire.EndCap = LineCap.Round;
                wire.LineJoin = LineJoin.Round;
                if (enabled != true) wire.DashStyle = DashStyle.Dot;
                g.DrawLines(wire, new Point[] { new Point(37, 91), new Point(37, 108), new Point(89, 108), new Point(89, 85) });
                wire.DashStyle = DashStyle.Solid;
                using (var screen = WindowStyle.Rounded(new RectangleF(60, 44, 57, 38), 4))
                using (var phone = WindowStyle.Rounded(new RectangleF(24, 59, 26, 41), 5))
                {
                    g.FillPath(face, screen);
                    g.DrawPath(wire, screen);
                    g.DrawLine(wire, 89, 82, 89, 90);
                    g.DrawLine(wire, 78, 91, 100, 91);
                    g.FillPath(face, phone);
                    g.DrawPath(wire, phone);
                    g.DrawLine(wire, 34, 64, 40, 64);
                    g.FillEllipse(light, 35, 91, 4, 4);
                }
                if (enabled == true)
                    g.DrawLines(wire, new Point[] { new Point(82, 63), new Point(87, 68), new Point(97, 57) });
                else
                    g.DrawLine(wire, 83, 63, 95, 63);
                g.FillEllipse(light, 58, 105, 6, 6);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { headlineFont.Dispose(); endpointFont.Dispose(); tip.Dispose(); }
        }
    }
}
