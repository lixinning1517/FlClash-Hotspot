using System;

namespace ProxySwitch
{
    internal static class HotspotRule
    {
        internal static SwitchResult Apply(string hotspot, ProxyEndpoint endpoint, string[] connectedSsids, IProxySettings settings)
        {
            if (String.IsNullOrEmpty(hotspot))
                throw new ArgumentException("请先指定手机热点的 Wi-Fi 名称。", "hotspot");
            if (connectedSsids == null)
                throw new ArgumentNullException("connectedSsids", "无法确认当前 Wi-Fi 连接。");

            bool connected = Array.Exists(connectedSsids, ssid => String.Equals(ssid, hotspot, StringComparison.Ordinal));
            return ProxyOperations.Apply(settings, endpoint, connected);
        }
    }
}
