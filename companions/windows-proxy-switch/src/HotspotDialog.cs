using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal sealed class HotspotDialog : Form
    {
        private readonly Font bodyFont = new Font("Microsoft YaHei UI", 10F);
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
        private readonly ComboBox name = new ComboBox();
        private readonly TextBox address = new TextBox();
        private readonly TextBox port = new TextBox();
        private readonly LinkLabel useCurrent = WindowStyle.Link("使用当前 Wi-Fi", 1);
        private readonly LinkLabel useGateway = WindowStyle.Link("填入当前热点的网关 IP", 4);
        private readonly Label hint = new Label();
        private readonly Color neutral;
        private readonly Color error;

        private readonly bool requireHotspot;
        internal string SelectedSsid { get; private set; }
        internal ProxyEndpoint SelectedEndpoint { get; private set; }

        internal HotspotDialog(string ssid, ProxyEndpoint endpoint, bool requireHotspot)
        {
            this.requireHotspot = requireHotspot;
            SuspendLayout();
            Font = bodyFont;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "配置热点代理";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = WindowStyle.Paper;
            ForeColor = WindowStyle.Ink;
            neutral = WindowStyle.Muted;
            error = WindowStyle.Contrast ? SystemColors.WindowText : Color.FromArgb(146, 63, 28);
            var layout = WindowStyle.Column(342, new Padding(24, 20, 24, 20));
            Controls.Add(layout);

            var title = WindowStyle.Label("配置热点代理", WindowStyle.Ink);
            title.Font = titleFont;
            title.Margin = new Padding(0, 0, 0, 5);
            layout.Controls.Add(title, 0, 0);
            var help = WindowStyle.Label("填写手机代理地址和混合端口。", neutral);
            help.Margin = new Padding(0, 0, 0, 19);
            layout.Controls.Add(help, 0, 1);
            var field = WindowStyle.Label(requireHotspot ? "目标 Wi-Fi（SSID）" : "目标 Wi-Fi（自动切换时使用）", WindowStyle.Ink);
            field.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(field, 0, 2);

            name.Dock = DockStyle.Top;
            name.AccessibleName = field.Text;
            name.DropDownStyle = ComboBoxStyle.DropDown;
            name.IntegralHeight = true;
            name.Margin = Padding.Empty;
            name.TabIndex = 0;
            name.Text = ssid ?? String.Empty;
            name.TextChanged += delegate { ShowHint(String.Empty, false); };
            layout.Controls.Add(name, 0, 3);

            useCurrent.Margin = new Padding(0, 8, 0, 0);
            useCurrent.LinkClicked += UseCurrentClick;
            layout.Controls.Add(useCurrent, 0, 4);

            var fields = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2,
                Margin = new Padding(0, 16, 0, 0), TabIndex = 2 };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 74));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
            fields.Controls.Add(WindowStyle.Label("手机代理 IP", WindowStyle.Ink), 0, 0);
            fields.Controls.Add(WindowStyle.Label("混合端口", WindowStyle.Ink), 1, 0);
            address.AccessibleName = "手机代理 IP";
            address.MaxLength = 64;
            address.Dock = DockStyle.Top;
            address.Margin = new Padding(0, 6, 12, 0);
            address.TabIndex = 0;
            address.Text = endpoint == null ? String.Empty : endpoint.Address;
            fields.Controls.Add(address, 0, 1);
            port.AccessibleName = "混合端口";
            port.MaxLength = 5;
            port.Dock = DockStyle.Top;
            port.Margin = new Padding(0, 6, 0, 0);
            port.TabIndex = 1;
            port.Text = endpoint == null ? String.Empty : endpoint.Port.ToString(CultureInfo.InvariantCulture);
            fields.Controls.Add(port, 1, 1);
            layout.Controls.Add(fields, 0, 5);

            useGateway.TabIndex = 3;
            useGateway.Margin = new Padding(0, 8, 0, 0);
            useGateway.LinkClicked += UseGatewayClick;
            layout.Controls.Add(useGateway, 0, 6);

            hint.AutoSize = true;
            hint.UseMnemonic = false;
            hint.Dock = DockStyle.Fill;
            hint.Margin = new Padding(0, 9, 0, 0);
            hint.Visible = false;
            layout.Controls.Add(hint, 0, 7);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.AutoSize = true;
            actions.Dock = DockStyle.Fill;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.Margin = new Padding(0, 20, 0, 0);
            actions.TabIndex = 4;
            Button cancel = new Button();
            cancel.Text = "取消";
            WindowStyle.StyleButton(cancel, false);
            cancel.Margin = new Padding(0, 0, 8, 0);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.TabIndex = 1;
            Button save = new Button();
            save.Text = "保存";
            WindowStyle.StyleButton(save, true);
            save.Margin = Padding.Empty;
            save.TabIndex = 0;
            save.Click += SaveClick;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 8);
            CancelButton = cancel;
            AcceptButton = save;
            ResumeLayout(true);
            ActiveControl = requireHotspot && String.IsNullOrEmpty(ssid) ? (Control)name : address;
        }

        private async void UseCurrentClick(object sender, EventArgs e)
        {
            useCurrent.Enabled = false;
            ShowHint("正在读取 Wi-Fi 名称…", false);
            try
            {
                string[] ssids = await Task.Run(() => WifiNetworks.ConnectedSsids());
                if (IsDisposed || !Visible) return;
                string existing = name.Text;
                name.Items.Clear();
                name.Text = existing;
                if (ssids.Length == 0)
                {
                    ShowHint("当前没有已连接的 Wi-Fi。可以直接输入热点名称。", false);
                }
                else if (ssids.Length == 1)
                {
                    name.Text = ssids[0];
                    ShowHint("已填入当前 Wi-Fi 名称。", false);
                }
                else
                {
                    name.Items.AddRange(ssids);
                    ShowHint("检测到多个 Wi-Fi，请从列表中选择要匹配的热点。", false);
                    name.Focus();
                    name.DroppedDown = true;
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && Visible) ShowHint("未能读取 Wi-Fi 名称。" + ex.Message, true);
            }
            finally
            {
                if (!IsDisposed) useCurrent.Enabled = true;
            }
        }

        private async void UseGatewayClick(object sender, EventArgs e)
        {
            useGateway.Enabled = false;
            string hotspot = name.Text;
            string originalAddress = address.Text;
            ShowHint("正在读取当前热点的网关…", false);
            try
            {
                string gateway = await Task.Run(() => WifiNetworks.ConnectedGateway(hotspot));
                if (IsDisposed || !Visible || name.Text != hotspot || address.Text != originalAddress) return;
                address.Text = gateway;
                ShowHint("已填入 Wi-Fi 网关。端口请以手机代理应用显示的为准。", false);
                port.Focus();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && Visible) ShowHint(ex.Message, true);
            }
            finally
            {
                if (!IsDisposed) useGateway.Enabled = true;
            }
        }

        private void SaveClick(object sender, EventArgs e)
        {
            string value = name.Text;
            string problem = null;
            if (value.Length == 0 && requireHotspot)
                problem = "请输入热点名称，也可以使用当前 Wi-Fi。";
            else
            {
                try
                {
                    if (new UTF8Encoding(false, true).GetByteCount(value) > 32)
                        problem = "热点名称按 UTF-8 编码最多可占 32 个字节。";
                }
                catch (EncoderFallbackException)
                {
                    problem = "热点名称包含无法用 UTF-8 编码的字符。";
                }
            }
            if (problem != null)
            {
                ShowHint(problem, true);
                name.Focus();
                return;
            }
            ProxyEndpoint endpoint;
            if (!ProxyEndpoint.TryCreate(address.Text, port.Text, out endpoint))
            {
                ShowHint("请输入有效的手机代理 IP 和 1–65535 之间的端口。", true);
                address.Focus();
                return;
            }
            SelectedSsid = value;
            SelectedEndpoint = endpoint;
            DialogResult = DialogResult.OK;
        }

        private void ShowHint(string text, bool isError)
        {
            hint.Text = text;
            hint.ForeColor = isError ? error : neutral;
            hint.Visible = text.Length > 0;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { bodyFont.Dispose(); titleFont.Dispose(); }
        }
    }
}
