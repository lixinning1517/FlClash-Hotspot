using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ProxySwitch
{
    internal static class ProxyTests
    {
        private const int Direct = 1, Manual = 2, Pac = 4, Wpad = 8;
        private const string Server = "http=localhost:8080;https=localhost:8443";
        private static readonly ProxyEndpoint Endpoint = MakeEndpoint("192.0.2.10", "7890");

        private sealed class MemorySettings : IProxySettings
        {
            public ProxySnapshot Current;
            public int Reads, Writes, Notifications;
            public int FailOnRead;
            public bool FailOnWrite, FailOnNotify, IgnoreWrite;

            public MemorySettings(int flags, string server)
            {
                Current = new ProxySnapshot(flags, server);
            }

            public ProxySnapshot Read()
            {
                Reads++;
                if (Reads == FailOnRead)
                    throw new Win32Exception(5);
                return Current;
            }

            public void Write(int flags, string server)
            {
                Writes++;
                if (FailOnWrite)
                    throw new Win32Exception(5);
                if (!IgnoreWrite)
                    Current = new ProxySnapshot(flags, server ?? Current.Server);
            }

            public void NotifyChanged()
            {
                Notifications++;
                if (FailOnNotify)
                    throw new Win32Exception(5);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static ProxyEndpoint MakeEndpoint(string address, string port)
        {
            ProxyEndpoint endpoint;
            Check(ProxyEndpoint.TryCreate(address, port, out endpoint), "Expected a valid proxy endpoint.");
            return endpoint;
        }

        private static void ExpectFailure(Action action, string message)
        {
            try { action(); }
            catch (Exception) { return; }
            throw new InvalidOperationException(message);
        }

        private static void TogglePreservesOtherSettings()
        {
            const int initial = Direct | Pac | Wpad | 0x40;
            var settings = new MemorySettings(initial, Server);
            var enabled = ProxyOperations.Apply(settings, Endpoint, null);
            Check(enabled.State.Flags == (initial | Manual), "Enabling changed unrelated flags.");
            Check(enabled.State.Server == Endpoint.Server, "The configured endpoint was not applied.");
            Check(!enabled.NeedsAddress && String.IsNullOrEmpty(enabled.Notice), "Unexpected prompt after enabling.");
            var disabled = ProxyOperations.Apply(settings, Endpoint, null);
            Check(disabled.State.Flags == initial && disabled.State.Server == Endpoint.Server, "Turning off lost settings.");
            Check(settings.Writes == 2 && settings.Notifications == 2, "Each change should write and notify once.");

            settings.Current = new ProxySnapshot(Direct | Manual, Server);
            Check(ProxyOperations.Apply(settings, Endpoint, false).State.Server == Server && settings.Writes == 2,
                "Turning off the hotspot proxy changed an unrelated active proxy.");
        }

        private static void HandleMissingAddress()
        {
            var settings = new MemorySettings(Direct | Manual, Server);
            var enabled = ProxyOperations.Apply(settings, null, true);
            Check(enabled.NeedsAddress && enabled.State.Server == Server, "An existing Windows address is not app configuration.");
            Check(settings.Writes == 0 && settings.Notifications == 0, "Missing address caused a system change.");

            settings.Current = new ProxySnapshot(Manual, Endpoint.Server);
            var disabled = ProxyOperations.Apply(settings, Endpoint, false);
            Check(!disabled.NeedsAddress && disabled.State.Flags == Direct, "Disabling the sole manual flag should restore DIRECT.");
            Check(settings.Writes == 1 && settings.Notifications == 1, "Disabling should notify Windows.");
        }

        private static void SkipRedundantChanges()
        {
            var settings = new MemorySettings(Direct | Manual, Endpoint.Server);
            Check(ProxyOperations.Apply(settings, Endpoint, true).State.Flags == (Direct | Manual), "Already enabled state lost.");
            settings.Current = new ProxySnapshot(Direct | Pac, Server);
            Check(ProxyOperations.Apply(settings, Endpoint, false).State.Flags == (Direct | Pac), "Already disabled state lost.");
            Check(settings.Writes == 0 && settings.Notifications == 0, "Redundant operations should not write or notify.");
        }

        private static void ReportFailures()
        {
            var unreadable = new MemorySettings(Direct, Server) { FailOnRead = 1 };
            ExpectFailure(delegate { ProxyOperations.Apply(unreadable, Endpoint, true); }, "An initial read failure was hidden.");
            Check(unreadable.Writes == 0 && unreadable.Notifications == 0, "A failed read caused a change.");

            var unwritable = new MemorySettings(Direct, Server) { FailOnWrite = true };
            ExpectFailure(delegate { ProxyOperations.Apply(unwritable, Endpoint, true); }, "A write failure was hidden.");
            Check(unwritable.Current.Flags == Direct && unwritable.Notifications == 0, "A failed write was announced.");

            var unannounced = new MemorySettings(Direct, Server) { FailOnNotify = true };
            var result = ProxyOperations.Apply(unannounced, Endpoint, true);
            Check(result.State.Flags == (Direct | Manual) && !String.IsNullOrWhiteSpace(result.Notice),
                "A notification failure should return the observed state and a warning.");
            Check(unannounced.Reads >= 2 && unannounced.Writes == 1, "Notification failure must still verify the committed change.");

            var ignored = new MemorySettings(Direct, Server) { IgnoreWrite = true };
            result = ProxyOperations.Apply(ignored, Endpoint, true);
            Check(result.State.Flags == Direct && !String.IsNullOrWhiteSpace(result.Notice),
                "A rejected change should return the observed state and a warning.");

            var unverifiable = new MemorySettings(Direct, Server) { FailOnRead = 2 };
            ExpectFailure(delegate { ProxyOperations.Apply(unverifiable, Endpoint, true); }, "A failed verification was hidden.");
            Check(unverifiable.Writes == 1 && unverifiable.Current.Flags == (Direct | Manual),
                "A failed verification should not reverse the committed change.");
        }

        private static void FollowHotspotConnections()
        {
            const string hotspot = "My Phone";
            const int baseline = Direct | Pac | Wpad;
            var settings = new MemorySettings(baseline, Server);
            string[] connected = { "Office", hotspot };
            var result = HotspotRule.Apply(hotspot, Endpoint, connected, settings);
            Check(result.State.Flags == (baseline | Manual), "A matching SSID on a second adapter should enable the proxy.");
            HotspotRule.Apply(hotspot, Endpoint, connected, settings);
            Check(settings.Writes == 1 && settings.Notifications == 1, "Polling the same connection wrote repeatedly.");
            result = HotspotRule.Apply(hotspot, Endpoint, new[] { "Office" }, settings);
            Check(result.State.Flags == baseline, "Switching directly to another Wi-Fi should disable the proxy.");
            HotspotRule.Apply(hotspot, Endpoint, connected, settings);
            result = HotspotRule.Apply(hotspot, Endpoint, new string[0], settings);
            Check(result.State.Flags == baseline, "A confirmed Wi-Fi disconnect should disable the proxy.");
            HotspotRule.Apply(hotspot, Endpoint, new string[0], settings);
            result = HotspotRule.Apply(hotspot, Endpoint, connected, settings);
            Check(result.State.Flags == (baseline | Manual), "Reconnecting should enable the proxy again.");
            Check(settings.Writes == 5 && settings.Notifications == 5, "Only connection transitions should write and notify.");
        }

        private static void MatchActualSsidExactly()
        {
            var settings = new MemorySettings(Direct, Server);
            const string hotspot = "My Phone";
            string[] different = { "my phone", " My Phone", "My Phone ", "My Phone 2" };
            foreach (string ssid in different)
            {
                var result = HotspotRule.Apply(hotspot, Endpoint, new[] { ssid }, settings);
                Check(result.State.Flags == Direct, "Unexpected SSID match: '" + ssid + "'.");
            }
            Check(settings.Writes == 0, "A similar SSID should not turn the proxy on.");
            var exact = HotspotRule.Apply(" My Phone ", Endpoint, new[] { " My Phone " }, settings);
            Check(exact.State.Flags == (Direct | Manual), "Spaces in an exact SSID must be preserved.");
            // Windows may suffix a saved profile name even when the actual SSID has no suffix.
            var wrongName = HotspotRule.Apply("My Phone 2", Endpoint, new[] { hotspot }, settings);
            Check(wrongName.State.Flags == Direct, "A numbered profile name must not match a different SSID.");
        }

        private static void HandleHotspotErrors()
        {
            var settings = new MemorySettings(Direct | Manual, Endpoint.Server);
            ExpectFailure(delegate { HotspotRule.Apply("", Endpoint, new string[0], settings); }, "Empty hotspot was accepted.");
            ExpectFailure(delegate { HotspotRule.Apply(null, Endpoint, new string[0], settings); }, "Missing hotspot was accepted.");
            ExpectFailure(delegate { HotspotRule.Apply("Phone", Endpoint, null, settings); }, "Unknown Wi-Fi state was treated as disconnected.");
            Check(settings.Writes == 0 && settings.Notifications == 0 && settings.Current.Flags == (Direct | Manual),
                "An unknown connection or missing target changed the proxy.");

            var noAddress = new MemorySettings(Direct, "");
            var result = HotspotRule.Apply("Phone", null, new[] { "Phone" }, noAddress);
            Check(result.NeedsAddress && noAddress.Writes == 0, "A missing proxy address should be reported.");
            settings.FailOnWrite = true;
            ExpectFailure(delegate { HotspotRule.Apply("Phone", Endpoint, new string[0], settings); }, "Hotspot change hid a proxy write failure.");
            Check(settings.Current.Flags == (Direct | Manual) && settings.Notifications == 0, "A failed write was treated as a change.");
        }

        private static void SaveAndReloadPersonalEndpoint()
        {
            ProxyEndpoint invalid;
            Check(!ProxyEndpoint.TryCreate("192.0.2.10", "65536", out invalid), "An invalid port was accepted.");
            Check(!ProxyEndpoint.TryCreate("http://192.0.2.10", "7890", out invalid), "A URL was accepted as an address.");
            Check(MakeEndpoint("2001:db8::1", "8080").Server == "[2001:db8::1]:8080", "IPv6 proxy formatting is invalid.");
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".conf");
            try
            {
                var fresh = HotspotPreferences.LoadFrom(file);
                Check(fresh.Endpoint == null && !fresh.Enabled, "Fresh settings unexpectedly contain an address.");
                File.WriteAllText(file, "enabled=1\nssid64=TXkgUGhvbmU=\n");
                var legacy = HotspotPreferences.LoadFrom(file);
                Check(legacy.Ssid == "My Phone" && legacy.Endpoint == null && !legacy.Enabled,
                    "Legacy settings must keep the SSID and ask for an explicit address.");
                new HotspotPreferences { Ssid = legacy.Ssid, Endpoint = Endpoint, Enabled = true }.SaveTo(file);
                var saved = HotspotPreferences.LoadFrom(file);
                Check(saved.Ssid == "My Phone" && saved.Endpoint.Server == Endpoint.Server && saved.Enabled,
                    "A personal endpoint was not saved.");
            }
            finally { File.Delete(file); }
        }

        private static Control[] Descendants(Control parent)
        {
            return parent.Controls.Cast<Control>().SelectMany(item => new[] { item }.Concat(Descendants(item))).ToArray();
        }

        private static void OpenFromTrayWithoutChangingProxy()
        {
            foreach (bool automatic in new[] { false, true })
            {
                var settings = new MemorySettings(Direct | Manual, Server);
                var initial = new HotspotPreferences { Enabled = automatic, Ssid = "My Phone",
                    Endpoint = automatic ? Endpoint : null };
                using (var open = new EventWaitHandle(false, EventResetMode.AutoReset))
                using (var resume = new EventWaitHandle(false, EventResetMode.AutoReset))
                using (var app = new ProxyApplication(settings, open, resume, initial))
                {
                    app.Window.StartPosition = FormStartPosition.Manual;
                    app.Window.Location = new Point(-20000, -20000);
                    Check(!app.Window.Visible, "The background application unexpectedly opened the window.");
                    app.TrayMouseClick(null, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
                    Check(app.Window.Visible && app.Window.WindowState == FormWindowState.Normal, "Tray click did not open the window.");
                    var address = Descendants(app.Window).OfType<Label>()
                        .Single(item => item.AccessibleDescription == "代理服务器地址");
                    Check(address.Text == (automatic ? Endpoint.Server : "尚未设置代理地址"),
                        "The status card must show the configured address or the empty state.");
                    Check(!address.CanSelect && !address.TabStop && address.Cursor == Cursors.Default,
                        "The status card address must behave like static text.");
                    app.Window.WindowState = FormWindowState.Minimized;
                    app.TrayMouseClick(null, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
                    Check(app.Window.Visible && app.Window.WindowState == FormWindowState.Normal,
                        "Tray click did not restore the window. Visible=" + app.Window.Visible + ", state=" + app.Window.WindowState);
                    Check(settings.Writes == 0, "Opening the tray window changed Windows proxy settings.");
                }
            }
        }

        private static void VerifyAddressEditor()
        {
            using (var dialog = new HotspotDialog(String.Empty, null, true))
            {
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(-20000, -20000);
                dialog.Show();
                var address = Descendants(dialog).OfType<TextBox>().Single(item => item.AccessibleName == "手机代理 IP");
                var port = Descendants(dialog).OfType<TextBox>().Single(item => item.AccessibleName == "混合端口");
                var hotspot = Descendants(dialog).OfType<ComboBox>().Single();
                Check(address.Text.Length == 0 && port.Text.Length == 0, "A fresh dialog prefilled a proxy address.");
                address.Text = Endpoint.Address;
                port.Text = "0";
                hotspot.Text = "My Phone";
                dialog.AcceptButton.PerformClick();
                Check(dialog.DialogResult != DialogResult.OK, "The dialog accepted an invalid port.");
                port.Text = "7890";
                dialog.AcceptButton.PerformClick();
                Check(dialog.DialogResult == DialogResult.OK && dialog.SelectedEndpoint.Server == Endpoint.Server &&
                    dialog.SelectedSsid == "My Phone", "The dialog did not return the entered Wi-Fi and proxy address.");
            }
        }

        private static void MatchUninstallerToRegisteredProduct()
        {
            const string folder = @"C:\Custom Apps\ProxySwitch\";
            const string productCode = "{E377907F-6007-40C3-8D8F-F7753082DD56}";
            Check(UninstallProgram.BuildArguments(folder, @"c:\custom apps\proxyswitch", productCode.ToLowerInvariant()) ==
                "/x " + productCode + " /qb! /norestart", "The uninstaller did not target the registered product.");
            Check(UninstallProgram.BuildArguments(folder, @"C:\Different Folder", productCode) == null,
                "An uninstaller outside its installation directory could remove a product.");
            Check(UninstallProgram.BuildArguments(folder, folder, "{Invalid Product Code}") == null &&
                UninstallProgram.BuildArguments(folder, folder, null) == null,
                "The uninstaller accepted a missing or malformed product code.");
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                TogglePreservesOtherSettings();
                HandleMissingAddress();
                SkipRedundantChanges();
                ReportFailures();
                FollowHotspotConnections();
                MatchActualSsidExactly();
                HandleHotspotErrors();
                SaveAndReloadPersonalEndpoint();
                OpenFromTrayWithoutChangingProxy();
                VerifyAddressEditor();
                MatchUninstallerToRegisteredProduct();
                using (var paintTests = new RuleSwitchPaintTests())
                    paintTests.CheckReusedBuffer();
                Console.WriteLine("Proxy, hotspot, configuration, tray window and uninstaller tests passed.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }
}
