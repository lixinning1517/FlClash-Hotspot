using System;
using System.Drawing;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal sealed class SwitchWindow : Form
    {
        private readonly Font bodyFont = new Font("Microsoft YaHei UI", 10f);
        private readonly Font headingFont = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
        private readonly ProxyStatusPanel hero = new ProxyStatusPanel();
        private readonly RuleSwitch mode = new RuleSwitch();
        private readonly Label hotspotName = WindowStyle.Label("", WindowStyle.Ink);
        private readonly Label currentWifi = WindowStyle.Label("", WindowStyle.Ink);
        private readonly Label monitorMessage = WindowStyle.Label("", WindowStyle.Muted);
        private readonly Label feedback = WindowStyle.Label("", WindowStyle.Muted);
        private readonly Button manual = new Button();
        private readonly LinkLabel settings = WindowStyle.Link("配置代理…", 0);
        private readonly ToolTip tip = new ToolTip();

        internal event EventHandler ToggleRequested;
        internal event EventHandler ConfigurationRequested;
        internal event EventHandler AutomaticModeRequested;

        internal SwitchWindow()
        {
            SuspendLayout();
            Text = "代理开关";
            Font = bodyFont;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = WindowStyle.Canvas;
            ForeColor = WindowStyle.Ink;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var root = WindowStyle.Column(406, new Padding(18, 16, 18, 14));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
            root.Controls.Add(hero, 0, 0);

            var card = new RuleCard { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill,
                Margin = Padding.Empty, Padding = new Padding(17, 12, 17, 16), BackColor = WindowStyle.Paper };
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 21));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var title = WindowStyle.Label("按热点自动切换", WindowStyle.Ink);
            title.Font = headingFont;
            card.Controls.Add(title, 0, 0);
            card.SetColumnSpan(title, 2);
            card.Controls.Add(mode, 2, 0);
            mode.Click += delegate { Raise(AutomaticModeRequested); };
            var separator = new Panel { BackColor = WindowStyle.Line, Dock = DockStyle.Fill,
                Height = 1, Margin = new Padding(0, 10, 0, 10) };
            card.Controls.Add(separator, 0, 1);
            card.SetColumnSpan(separator, 3);
            card.Controls.Add(WindowStyle.Label("当前 Wi-Fi", WindowStyle.Muted), 0, 2);
            ConfigureValue(currentWifi);
            card.Controls.Add(currentWifi, 1, 2);
            card.SetColumnSpan(currentWifi, 2);
            card.Controls.Add(WindowStyle.Label("目标热点", WindowStyle.Muted), 0, 3);
            ConfigureValue(hotspotName);
            card.Controls.Add(hotspotName, 1, 3);
            var edit = WindowStyle.Link("更换…", 1);
            edit.AccessibleName = "更换目标热点";
            edit.Anchor = AnchorStyles.Right;
            edit.LinkClicked += delegate { Raise(ConfigurationRequested); };
            card.Controls.Add(edit, 2, 3);
            root.Controls.Add(card, 0, 1);

            AddNotice(root, monitorMessage, 2);
            AddNotice(root, feedback, 3);
            var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill,
                ColumnCount = 2, Margin = new Padding(1, 13, 1, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            settings.LinkClicked += delegate { Raise(ConfigurationRequested); };
            footer.Controls.Add(settings, 0, 0);
            WindowStyle.StyleButton(manual, true);
            manual.Margin = Padding.Empty;
            manual.Click += delegate { Raise(ToggleRequested); };
            footer.Controls.Add(manual, 1, 0);
            root.Controls.Add(footer, 0, 4);
            Controls.Add(root);
            ShowState(null, null, false, null);
            ShowAutomation(false, null, null, null);
            ResumeLayout(true);
        }

        internal void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            BringToFront();
            Activate();
        }

        private void Raise(EventHandler action)
        {
            if (action != null) action(this, EventArgs.Empty);
        }

        private static void ConfigureValue(Label value)
        {
            value.AutoSize = false;
            value.Dock = DockStyle.Fill;
            value.Height = 31;
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.AutoEllipsis = true;
        }

        private static void AddNotice(TableLayoutPanel root, Label label, int row)
        {
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(1, 10, 1, 0);
            root.Controls.Add(label, 0, row);
        }

        internal void ShowState(bool? enabled, string server, bool automatic, string message)
        {
            hero.SetState(enabled, server);
            bool hasAddress = !String.IsNullOrWhiteSpace(server);
            settings.Visible = hasAddress;
            string automaticNote = automatic && enabled == false ? "Windows 自动代理配置已启用，部分连接仍可能使用代理。" : "";
            feedback.Text = String.IsNullOrEmpty(message) ? automaticNote :
                String.IsNullOrEmpty(automaticNote) ? message : message + Environment.NewLine + automaticNote;
            feedback.Visible = feedback.Text.Length != 0;
            manual.Text = !hasAddress ? "配置代理…" : !enabled.HasValue ? "重新读取状态" :
                enabled.Value ? "关闭热点代理" : "开启热点代理";
        }

        internal void ShowAutomation(bool enabled, string hotspot, string wifi, string message)
        {
            mode.Checked = enabled;
            mode.Invalidate();
            hotspotName.Text = String.IsNullOrEmpty(hotspot) ? "尚未设置" : hotspot;
            currentWifi.Text = !enabled ? "监测已暂停" : wifi ?? (message == null ? "识别中…" : "暂不可用");
            tip.SetToolTip(hotspotName, hotspotName.Text);
            tip.SetToolTip(currentWifi, currentWifi.Text);
            tip.SetToolTip(mode, enabled ? "暂停按热点自动切换" : "启用按热点自动切换");
            monitorMessage.Text = message ?? String.Empty;
            monitorMessage.Visible = !String.IsNullOrEmpty(message);
            manual.Visible = !enabled;
            AcceptButton = enabled ? null : manual;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { bodyFont.Dispose(); headingFont.Dispose(); tip.Dispose(); }
        }
    }
}
