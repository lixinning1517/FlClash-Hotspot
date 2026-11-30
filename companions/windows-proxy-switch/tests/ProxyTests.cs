using System;
using System.ComponentModel;

namespace ProxySwitch
{
    internal static class ProxyTests
    {
        private const int Direct = 1, Manual = 2, Pac = 4, Wpad = 8;
        private const string Server = "http=localhost:8080;https=localhost:8443";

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

            public void WriteFlags(int flags)
            {
                Writes++;
                if (FailOnWrite)
                    throw new Win32Exception(5);
                if (!IgnoreWrite)
                    Current = new ProxySnapshot(flags, Current.Server);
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
            var enabled = ProxyOperations.Apply(settings, null);
            Check(enabled.State.Flags == (initial | Manual), "Enabling changed unrelated flags.");
            Check(enabled.State.Server == Server, "The saved per-protocol addresses changed.");
            Check(!enabled.NeedsAddress && String.IsNullOrEmpty(enabled.Notice), "Unexpected prompt after enabling.");
            var disabled = ProxyOperations.Apply(settings, null);
            Check(disabled.State.Flags == initial && disabled.State.Server == Server, "Turning off lost settings.");
            Check(settings.Writes == 2 && settings.Notifications == 2, "Each change should write and notify once.");

            settings.Current = new ProxySnapshot(Direct | Manual, Server);
            Check(ProxyOperations.Apply(settings, null).State.Flags == Direct, "Toggle ignored an external change.");
        }

        private static void HandleMissingAddress()
        {
            var settings = new MemorySettings(Direct, "");
            var enabled = ProxyOperations.Apply(settings, true);
            Check(enabled.NeedsAddress && enabled.State.Flags == Direct, "Enabling without an address should prompt.");
            Check(settings.Writes == 0 && settings.Notifications == 0, "Missing address caused a system change.");

            settings.Current = new ProxySnapshot(Manual, "");
            var disabled = ProxyOperations.Apply(settings, false);
            Check(!disabled.NeedsAddress && disabled.State.Flags == Direct, "Disabling the sole manual flag should restore DIRECT.");
            Check(settings.Writes == 1 && settings.Notifications == 1, "Disabling should work without an address.");
        }

        private static void SkipRedundantChanges()
        {
            var settings = new MemorySettings(Direct | Manual, Server);
            Check(ProxyOperations.Apply(settings, true).State.Flags == (Direct | Manual), "Already enabled state lost.");
            settings.Current = new ProxySnapshot(Direct | Pac, Server);
            Check(ProxyOperations.Apply(settings, false).State.Flags == (Direct | Pac), "Already disabled state lost.");
            Check(settings.Writes == 0 && settings.Notifications == 0, "Redundant operations should not write or notify.");
        }

        private static void ReportFailures()
        {
            var unreadable = new MemorySettings(Direct, Server) { FailOnRead = 1 };
            ExpectFailure(delegate { ProxyOperations.Apply(unreadable, true); }, "An initial read failure was hidden.");
            Check(unreadable.Writes == 0 && unreadable.Notifications == 0, "A failed read caused a change.");

            var unwritable = new MemorySettings(Direct, Server) { FailOnWrite = true };
            ExpectFailure(delegate { ProxyOperations.Apply(unwritable, true); }, "A write failure was hidden.");
            Check(unwritable.Current.Flags == Direct && unwritable.Notifications == 0, "A failed write was announced.");

            var unannounced = new MemorySettings(Direct, Server) { FailOnNotify = true };
            var result = ProxyOperations.Apply(unannounced, true);
            Check(result.State.Flags == (Direct | Manual) && !String.IsNullOrWhiteSpace(result.Notice),
                "A notification failure should return the observed state and a warning.");
            Check(unannounced.Reads >= 2 && unannounced.Writes == 1, "Notification failure must still verify the committed change.");

            var ignored = new MemorySettings(Direct, Server) { IgnoreWrite = true };
            result = ProxyOperations.Apply(ignored, true);
            Check(result.State.Flags == Direct && !String.IsNullOrWhiteSpace(result.Notice),
                "A rejected change should return the observed state and a warning.");

            var unverifiable = new MemorySettings(Direct, Server) { FailOnRead = 2 };
            ExpectFailure(delegate { ProxyOperations.Apply(unverifiable, true); }, "A failed verification was hidden.");
            Check(unverifiable.Writes == 1 && unverifiable.Current.Flags == (Direct | Manual),
                "A failed verification should not reverse the committed change.");
        }

        private static void FollowHotspotConnections()
        {
            const string hotspot = "My Phone";
            const int baseline = Direct | Pac | Wpad;
            var settings = new MemorySettings(baseline, Server);
            string[] connected = { "Office", hotspot };
            var result = HotspotRule.Apply(hotspot, connected, settings);
            Check(result.State.Flags == (baseline | Manual), "A matching SSID on a second adapter should enable the proxy.");
            HotspotRule.Apply(hotspot, connected, settings);
            Check(settings.Writes == 1 && settings.Notifications == 1, "Polling the same connection wrote repeatedly.");
            result = HotspotRule.Apply(hotspot, new[] { "Office" }, settings);
            Check(result.State.Flags == baseline, "Switching directly to another Wi-Fi should disable the proxy.");
            HotspotRule.Apply(hotspot, connected, settings);
            result = HotspotRule.Apply(hotspot, new string[0], settings);
            Check(result.State.Flags == baseline, "A confirmed Wi-Fi disconnect should disable the proxy.");
            HotspotRule.Apply(hotspot, new string[0], settings);
            result = HotspotRule.Apply(hotspot, connected, settings);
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
                var result = HotspotRule.Apply(hotspot, new[] { ssid }, settings);
                Check(result.State.Flags == Direct, "Unexpected SSID match: '" + ssid + "'.");
            }
            Check(settings.Writes == 0, "A similar SSID should not turn the proxy on.");
            var exact = HotspotRule.Apply(" My Phone ", new[] { " My Phone " }, settings);
            Check(exact.State.Flags == (Direct | Manual), "Spaces in an exact SSID must be preserved.");
            // Windows may suffix a saved profile name even when the actual SSID has no suffix.
            var wrongName = HotspotRule.Apply("My Phone 2", new[] { hotspot }, settings);
            Check(wrongName.State.Flags == Direct, "A numbered profile name must not match a different SSID.");
        }

        private static void HandleHotspotErrors()
        {
            var settings = new MemorySettings(Direct | Manual, Server);
            ExpectFailure(delegate { HotspotRule.Apply("", new string[0], settings); }, "Empty hotspot was accepted.");
            ExpectFailure(delegate { HotspotRule.Apply(null, new string[0], settings); }, "Missing hotspot was accepted.");
            ExpectFailure(delegate { HotspotRule.Apply("Phone", null, settings); }, "Unknown Wi-Fi state was treated as disconnected.");
            Check(settings.Writes == 0 && settings.Notifications == 0 && settings.Current.Flags == (Direct | Manual),
                "An unknown connection or missing target changed the proxy.");

            var noAddress = new MemorySettings(Direct, "");
            var result = HotspotRule.Apply("Phone", new[] { "Phone" }, noAddress);
            Check(result.NeedsAddress && noAddress.Writes == 0, "A missing proxy address should be reported.");
            settings.FailOnWrite = true;
            ExpectFailure(delegate { HotspotRule.Apply("Phone", new string[0], settings); }, "Hotspot change hid a proxy write failure.");
            Check(settings.Current.Flags == (Direct | Manual) && settings.Notifications == 0, "A failed write was treated as a change.");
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
                using (var paintTests = new RuleSwitchPaintTests())
                    paintTests.CheckReusedBuffer();
                Console.WriteLine("Proxy, hotspot and switch repaint tests passed.");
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
