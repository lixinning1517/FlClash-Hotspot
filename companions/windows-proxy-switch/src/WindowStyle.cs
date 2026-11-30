using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal static class WindowStyle
    {
        internal static readonly bool Contrast = SystemInformation.HighContrast;
        internal static readonly Color Canvas = Contrast ? SystemColors.Control : Color.FromArgb(242, 246, 245);
        internal static readonly Color Paper = Contrast ? SystemColors.Window : Color.White;
        internal static readonly Color Ink = Contrast ? SystemColors.WindowText : Color.FromArgb(24, 43, 41);
        internal static readonly Color Muted = Contrast ? SystemColors.WindowText : Color.FromArgb(79, 103, 98);
        internal static readonly Color Accent = Contrast ? SystemColors.HotTrack : Color.FromArgb(0, 108, 89);
        internal static readonly Color Line = Contrast ? SystemColors.WindowFrame : Color.FromArgb(218, 228, 224);

        internal static TableLayoutPanel Column(int width, Padding padding)
        {
            var layout = new TableLayoutPanel {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty,
                Padding = padding, ColumnCount = 1, GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            return layout;
        }

        internal static Label Label(string text, Color color)
        {
            return new Label { Text = text, ForeColor = color, BackColor = Color.Transparent,
                AutoSize = true, Margin = Padding.Empty, UseMnemonic = false, Anchor = AnchorStyles.Left };
        }

        internal static LinkLabel Link(string text, int tabIndex)
        {
            return new LinkLabel { Text = text, TabIndex = tabIndex, AutoSize = true, Margin = Padding.Empty,
                LinkColor = Accent, ActiveLinkColor = Ink, VisitedLinkColor = Accent, BackColor = Color.Transparent,
                LinkBehavior = LinkBehavior.HoverUnderline, Anchor = AnchorStyles.Left, UseMnemonic = false };
        }

        internal static void StyleButton(Button button, bool primary)
        {
            button.AutoSize = true;
            button.FlatStyle = Contrast ? FlatStyle.System : FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Line;
            button.ForeColor = primary ? Color.White : Ink;
            button.BackColor = primary ? Accent : Paper;
            button.Padding = new Padding(12, 4, 12, 4);
            button.Cursor = Cursors.Hand;
        }

        internal static GraphicsPath Rounded(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class RuleCard : TableLayoutPanel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(WindowStyle.Canvas);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = WindowStyle.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 12 * g.DpiX / 96f))
            using (var fill = new SolidBrush(WindowStyle.Paper))
            using (var edge = new Pen(WindowStyle.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }
        }
    }

    internal sealed class RuleSwitch : CheckBox
    {
        internal RuleSwitch()
        {
            AutoCheck = false;
            AccessibleName = "按热点自动切换";
            BackColor = WindowStyle.Paper;
            Cursor = Cursors.Hand;
            Size = new Size(98, 32);
            Margin = Padding.Empty;
            Anchor = AnchorStyles.Right;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // WinForms reuses its paint buffer. Paint the whole switch, including the area behind the text.
            e.Graphics.Clear(BackColor);
            float scale = Height / 32f;
            float trackWidth = 37 * scale, trackHeight = 21 * scale;
            var track = new RectangleF(Width - trackWidth - 3 * scale, (Height - trackHeight) / 2, trackWidth, trackHeight);
            Color trackColor = Checked ? WindowStyle.Accent : WindowStyle.Muted;
            if (WindowStyle.Contrast) trackColor = Checked ? SystemColors.Highlight : SystemColors.WindowText;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = WindowStyle.Rounded(track, trackHeight / 2))
            using (var fill = new SolidBrush(trackColor))
                e.Graphics.FillPath(fill, path);
            float diameter = trackHeight - 6 * scale;
            float x = Checked ? track.Right - diameter - 3 * scale : track.Left + 3 * scale;
            using (var knob = new SolidBrush(WindowStyle.Contrast ? SystemColors.Window : Color.White))
                e.Graphics.FillEllipse(knob, x, track.Top + 3 * scale, diameter, diameter);
            TextRenderer.DrawText(e.Graphics, Checked ? "已启用" : "已暂停", Font,
                new Rectangle(0, 0, (int)track.Left - 4, Height), WindowStyle.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1));
        }
    }
}
