using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("代理开关")]
[assembly: AssemblyDescription("Windows 手动代理开关")]
[assembly: AssemblyProduct("热点代理开关")]
[assembly: AssemblyVersion("1.0.5.0")]

namespace ProxySwitch
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (Array.IndexOf(args, "--remove-login-startup") >= 0)
            {
                try
                {
                    LoginStartup.RemoveForExecutable(typeof(Program).Assembly.Location);
                    return 0;
                }
                catch (Exception)
                {
                    return 1;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                bool watch = Array.IndexOf(args, "--watch") >= 0;
                bool background = watch || Array.IndexOf(args, "--background") >= 0;
                if (Array.IndexOf(args, "--run-at-login") >= 0)
                    LoginStartup.SetEnabled(true);
                bool first;
                using (var resume = new EventWaitHandle(false, EventResetMode.AutoReset,
                    @"Local\ProxySwitch.Resume.95474f9b1ca34fc1bb29fb8c9215d93e"))
                using (var activation = new EventWaitHandle(false, EventResetMode.AutoReset,
                    @"Local\ProxySwitch.95474f9b1ca34fc1bb29fb8c9215d93e", out first))
                {
                    if (!first)
                    {
                        if (watch) resume.Set();
                        if (!background) activation.Set();
                        return 0;
                    }
                    using (var app = new ProxyApplication(new WindowsProxy(), activation, resume, HotspotPreferences.Load()))
                    {
                        if (!background) app.OpenWindow();
                        if (watch) app.SetAutomation(true);
                        Application.Run();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "代理开关", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }
    }

    internal sealed class ProxyApplication : IDisposable
    {
        internal readonly SwitchWindow Window = new SwitchWindow();
        private readonly IProxySettings settings;
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Icon onIcon = TrayIcons.Create(true);
        private readonly Icon offIcon = TrayIcons.Create(false);
        private readonly Icon unknownIcon = TrayIcons.Create(null);
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private ProxySnapshot current;
        private string notice;
        private bool explainedTray;
        private bool restoringWindow;
        private HotspotPreferences preferences;
        private bool checkingWifi;
        private bool quitting;
        private string monitorStatus;
        private string observedWifi;
        private HotspotDialog editor;
        private readonly Stopwatch sinceProbe = new Stopwatch();

        internal ProxyApplication(IProxySettings settings, EventWaitHandle activation, EventWaitHandle resume,
            HotspotPreferences initialPreferences)
        {
            this.settings = settings;
            preferences = initialPreferences;
            menu.Items.Add("打开主窗口", null, delegate { OpenWindow(); });
            var autoItem = menu.Items.Add("按热点自动切换", null, delegate { SetAutomation(!this.preferences.Enabled); }) as ToolStripMenuItem;
            var manualItem = menu.Items.Add("切换热点代理", null, delegate { Change(); });
            menu.Items.Add("配置代理…", null, delegate { EditHotspot(this.preferences.Enabled); });
            var loginItem = menu.Items.Add("登录后自动运行", null, delegate
            {
                try { LoginStartup.SetEnabled(!LoginStartup.IsEnabled()); }
                catch (Exception ex) { PresentIssue("无法更改登录启动项。" + ex.Message); }
            }) as ToolStripMenuItem;
            menu.Opening += delegate
            {
                autoItem.Checked = this.preferences.Enabled;
                autoItem.Enabled = editor == null;
                manualItem.Enabled = !this.preferences.Enabled && editor == null;
                try { loginItem.Checked = LoginStartup.IsEnabled(); }
                catch { loginItem.Enabled = false; }
            };
            menu.Items.Add("Windows 代理设置…", null, delegate { OpenSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { quitting = true; Application.ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += TrayMouseClick;
            Window.ToggleRequested += delegate
            {
                if (preferences.Endpoint == null)
                    EditHotspot(false);
                else if (current == null)
                    RefreshState(true);
                else
                    Change();
            };
            Window.ConfigurationRequested += delegate { EditHotspot(this.preferences.Enabled); };
            Window.AutomaticModeRequested += delegate { SetAutomation(!this.preferences.Enabled); };
            Window.Activated += delegate { RefreshState(false); };
            Window.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!quitting && this.preferences.Enabled && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    HideToTray();
                }
            };
            Window.FormClosed += delegate { quitting = true; Application.ExitThread(); };
            Window.Resize += delegate
            {
                if (!restoringWindow && Window.WindowState == FormWindowState.Minimized) HideToTray();
            };
            SetMonitorStatus(null);
            RefreshState(true);
            tray.Visible = true;
            timer.Interval = 1000;
            timer.Tick += delegate
            {
                if (resume.WaitOne(0)) SetAutomation(true);
                if (activation.WaitOne(0)) OpenWindow();
                if (this.preferences.Enabled)
                {
                    if (!checkingWifi && (!sinceProbe.IsRunning || sinceProbe.ElapsedMilliseconds >= 4000))
                        CheckNetwork();
                }
                else RefreshState(false);
            };
            timer.Start();
        }

        internal void TrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) OpenWindow();
        }

        private void HideToTray()
        {
            Window.Hide();
            if (!explainedTray)
            {
                tray.ShowBalloonTip(2500, "代理开关在托盘中运行", "单击托盘图标打开主窗口，右键可以退出。", ToolTipIcon.Info);
                explainedTray = true;
            }
        }

        internal void SetAutomation(bool enabled)
        {
            if (editor != null) OpenWindow();
            else if (enabled && (String.IsNullOrEmpty(preferences.Ssid) || preferences.Endpoint == null)) EditHotspot(true);
            else if (enabled != preferences.Enabled) SavePreferences(preferences.Ssid, preferences.Endpoint, enabled);
            else sinceProbe.Reset();
        }

        private void EditHotspot(bool enableAfterSave)
        {
            OpenWindow();
            if (editor != null) return;
            using (var dialog = new HotspotDialog(preferences.Ssid, preferences.Endpoint, enableAfterSave))
            {
                editor = dialog;
                DialogResult result;
                try { result = dialog.ShowDialog(Window); }
                finally { editor = null; }
                if (result == DialogResult.OK)
                    SavePreferences(dialog.SelectedSsid, dialog.SelectedEndpoint, enableAfterSave);
            }
        }

        private void SavePreferences(string ssid, ProxyEndpoint endpoint, bool enabled)
        {
            var next = new HotspotPreferences { Ssid = ssid, Endpoint = endpoint, Enabled = enabled };
            try { next.Save(); }
            catch (Exception ex) { PresentIssue("热点设置保存失败。" + ex.Message); return; }
            var previous = preferences.Endpoint;
            preferences = next;
            SetMonitorStatus(null);
            sinceProbe.Reset();
            try
            {
                if (previous != null && endpoint != null && previous.Server != endpoint.Server)
                {
                    SwitchResult result = ProxyOperations.Apply(settings, previous, false);
                    Render(result.State, result.Notice);
                }
                else RefreshState(true);
            }
            catch (Exception ex) { RefreshState(true); PresentIssue(ex.Message); }
        }

        private void SetMonitorStatus(string message, string wifi = null)
        {
            monitorStatus = message;
            observedWifi = wifi;
            Window.ShowAutomation(preferences.Enabled, preferences.Ssid, wifi, message);
        }

        private async void CheckNetwork()
        {
            checkingWifi = true;
            sinceProbe.Restart();
            HotspotPreferences rule = preferences;
            try
            {
                string[] networks = await Task.Run(() => WifiNetworks.ConnectedSsids());
                if (quitting || rule != preferences) return;
                SwitchResult result = HotspotRule.Apply(rule.Ssid, rule.Endpoint, networks, settings);
                if (current == null || current.Flags != result.State.Flags || current.Server != result.State.Server || notice != result.Notice)
                    Render(result.State, result.Notice);
                string wifi = networks.Length == 0 ? "未连接" : String.Join("、", networks);
                if (wifi != observedWifi || monitorStatus != null) SetMonitorStatus(null, wifi);
            }
            catch (Exception ex)
            {
                if (quitting || rule != preferences) return;
                RefreshState(false);
                string error = "正在等待下次检测。" + ex.Message;
                if (error != monitorStatus)
                {
                    SetMonitorStatus(error);
                    if (!Window.Visible)
                        tray.ShowBalloonTip(3000, "热点自动切换需要留意", ex.Message, ToolTipIcon.Warning);
                }
            }
            finally { checkingWifi = false; }
        }

        internal void OpenWindow()
        {
            restoringWindow = true;
            try { Window.RestoreFromTray(); }
            finally { restoringWindow = false; }
            if (editor != null)
            {
                editor.BringToFront();
                editor.Activate();
            }
            RefreshState(false);
        }

        private void OpenSettings()
        {
            try
            {
                using (Process.Start(new ProcessStartInfo("ms-settings:network-proxy") { UseShellExecute = true })) { }
            }
            catch (Exception ex)
            {
                PresentIssue("请从 Windows 设置打开「网络和 Internet → 代理」。" + ex.Message);
            }
        }

        private void Change()
        {
            try
            {
                SwitchResult result = ProxyOperations.Apply(settings, preferences.Endpoint, null);
                Render(result.State, result.Notice);
                if (result.NeedsAddress)
                    EditHotspot(false);
                else if (result.Notice != null && !Window.Visible)
                    OpenWindow();
            }
            catch (Exception ex)
            {
                RefreshState(true);
                PresentIssue(ex.Message);
            }
        }

        private void PresentIssue(string message)
        {
            OpenWindow();
            Render(current, message);
        }

        private void RefreshState(bool force)
        {
            try
            {
                ProxySnapshot actual = settings.Read();
                if (force || current == null || current.Flags != actual.Flags || current.Server != actual.Server)
                    Render(actual, null);
            }
            catch (Exception ex)
            {
                string error = "暂时无法读取 Windows 代理设置。" + ex.Message;
                if (force || current != null || notice != error)
                    Render(null, error);
            }
        }

        private void Render(ProxySnapshot state, string message)
        {
            current = state;
            notice = message;
            ProxyEndpoint endpoint = preferences.Endpoint;
            bool? enabled = state == null ? (bool?)null : ProxyOperations.UsesEndpoint(state, endpoint);
            string server = endpoint == null ? String.Empty : endpoint.Server;
            bool automatic = state != null &&
                (state.Flags & (ProxyOperations.AutomaticDetection | ProxyOperations.AutomaticScript)) != 0;
            if (message == null && enabled == false && (state.Flags & ProxyOperations.Manual) != 0)
                message = "Windows 正在使用另一项手动代理设置。";
            Window.ShowState(enabled, server, automatic, message);
            Icon icon = enabled == true ? onIcon : (enabled == false ? offIcon : unknownIcon);
            if (tray.Icon != icon)
                tray.Icon = icon;
            Window.Icon = icon;
            string status = enabled == true ? "已开启" : (enabled == false ? "已关闭" : "状态未知");
            tray.Text = "热点代理" + status + " · 单击打开主窗口";
        }

        public void Dispose()
        {
            quitting = true;
            timer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            Window.Dispose();
            onIcon.Dispose();
            offIcon.Dispose();
            unknownIcon.Dispose();
        }
    }
}
