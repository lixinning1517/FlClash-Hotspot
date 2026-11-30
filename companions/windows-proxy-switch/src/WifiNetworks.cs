using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace ProxySwitch
{
    internal static class WifiNetworks
    {
        private const int CurrentConnection = 7;
        private const int MaxNameLength = 256;
        private const int MaxSsidLength = 32;
        private static readonly UTF8Encoding SsidEncoding = new UTF8Encoding(false, true);

        private enum InterfaceState
        {
            NotReady, Connected, AdHocNetworkFormed, Disconnecting, Disconnected,
            Associating, Discovering, Authenticating
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct InterfaceInfo
        {
            public Guid Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxNameLength)]
            public string Description;
            public InterfaceState State;
        }

        // Only the prefix of WLAN_CONNECTION_ATTRIBUTES through
        // wlanAssociationAttributes.dot11Ssid is needed.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ConnectionInfo
        {
            public InterfaceState State;
            public int Mode;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxNameLength)]
            public string ProfileName;
            public uint SsidLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaxSsidLength)]
            public byte[] Ssid;
        }

        [DllImport("wlanapi.dll", ExactSpelling = true)]
        private static extern int WlanOpenHandle(int clientVersion, IntPtr reserved, out int version, out IntPtr client);

        [DllImport("wlanapi.dll", ExactSpelling = true)]
        private static extern int WlanCloseHandle(IntPtr client, IntPtr reserved);

        [DllImport("wlanapi.dll", ExactSpelling = true)]
        private static extern int WlanEnumInterfaces(IntPtr client, IntPtr reserved, out IntPtr interfaces);

        [DllImport("wlanapi.dll", ExactSpelling = true)]
        private static extern int WlanQueryInterface(IntPtr client, ref Guid id, int operation,
            IntPtr reserved, out int dataSize, out IntPtr data, IntPtr valueType);

        [DllImport("wlanapi.dll", ExactSpelling = true)]
        private static extern void WlanFreeMemory(IntPtr data);

        internal static string[] ConnectedSsids()
        {
            IntPtr client;
            int version;
            int status = WlanOpenHandle(2, IntPtr.Zero, out version, out client);
            if (status == 1062 || status == 1058) // WLAN AutoConfig is stopped or disabled.
                return new string[0];
            CheckStatus(status);

            try
            {
                IntPtr interfaces;
                CheckStatus(WlanEnumInterfaces(client, IntPtr.Zero, out interfaces));
                try
                {
                    List<Guid> connected = new List<Guid>();
                    int count = Marshal.ReadInt32(interfaces);
                    // WLAN_INTERFACE_INFO_LIST starts with a count and an index.
                    IntPtr entry = IntPtr.Add(interfaces, 2 * sizeof(int));
                    int stride = Marshal.SizeOf(typeof(InterfaceInfo));
                    for (int i = 0; i < count; i++, entry = IntPtr.Add(entry, stride))
                    {
                        InterfaceInfo info = (InterfaceInfo)Marshal.PtrToStructure(entry, typeof(InterfaceInfo));
                        if (info.State == InterfaceState.Disconnected || info.State == InterfaceState.NotReady)
                            continue;
                        if (!IsConnected(info.State))
                            throw NetworkChanging();
                        connected.Add(info.Id);
                    }
                    return ReadNames(client, connected);
                }
                finally { WlanFreeMemory(interfaces); }
            }
            finally { WlanCloseHandle(client, IntPtr.Zero); }
        }

        private static string[] ReadNames(IntPtr client, List<Guid> connected)
        {
            if (connected.Count == 0)
                return new string[0];

            Dictionary<Guid, string> known = new Dictionary<Guid, string>();
            try
            {
                // .NET Framework projects the OS WinRT types without a Windows SDK dependency.
                Type networkInfo = Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime", true);
                IEnumerable profiles = (IEnumerable)networkInfo.GetMethod("GetConnectionProfiles").Invoke(null, null);
                foreach (object profile in profiles)
                {
                    Type profileType = profile.GetType();
                    if (!(bool)profileType.GetProperty("IsWlanConnectionProfile").GetValue(profile, null))
                        continue;
                    int connectivity = Convert.ToInt32(profileType.GetMethod("GetNetworkConnectivityLevel").Invoke(profile, null));
                    if (connectivity == 0) // Remembered or currently without an IP connection.
                        continue;
                    object adapter = profileType.GetProperty("NetworkAdapter").GetValue(profile, null);
                    if (adapter == null)
                        continue;
                    Guid id = (Guid)adapter.GetType().GetProperty("NetworkAdapterId").GetValue(adapter, null);
                    if (!connected.Contains(id))
                        continue;
                    object details = profileType.GetProperty("WlanConnectionProfileDetails").GetValue(profile, null);
                    if (details == null)
                        continue;
                    string name;
                    try { name = (string)details.GetType().GetMethod("GetConnectedSsid").Invoke(details, null); }
                    catch (TargetInvocationException ex)
                    {
                        // ERROR_NO_UNICODE_TRANSLATION. The raw SSID can still be read.
                        if (ex.GetBaseException().HResult != unchecked((int)0x80070459))
                            throw;
                        continue;
                    }
                    if (!String.IsNullOrEmpty(name))
                        known[id] = name;
                }
            }
            catch (TargetInvocationException ex)
            {
                Exception cause = ex.GetBaseException();
                throw new InvalidOperationException("Windows 无法读取当前 Wi-Fi 连接。" + cause.Message, cause);
            }

            List<string> ssids = new List<string>();
            foreach (Guid id in connected)
            {
                string ssid;
                if (!known.TryGetValue(id, out ssid))
                    ssid = ReadSsid(client, id);
                if (!ssids.Contains(ssid))
                    ssids.Add(ssid);
            }
            return ssids.ToArray();
        }

        private static string ReadSsid(IntPtr client, Guid id)
        {
            IntPtr data;
            int size;
            int status = WlanQueryInterface(client, ref id, CurrentConnection, IntPtr.Zero,
                out size, out data, IntPtr.Zero);
            if (status == 5023) // Interface disconnected between enumeration and query.
                throw NetworkChanging();
            CheckStatus(status);
            try
            {
                if (size < Marshal.SizeOf(typeof(ConnectionInfo)) || data == IntPtr.Zero)
                    throw new InvalidOperationException("Windows 返回的 Wi-Fi 连接信息不完整。");
                ConnectionInfo info = (ConnectionInfo)Marshal.PtrToStructure(data, typeof(ConnectionInfo));
                if (!IsConnected(info.State))
                    throw NetworkChanging();
                if (info.SsidLength == 0 || info.SsidLength > MaxSsidLength)
                    throw new InvalidOperationException("Windows 无法确定已连接 Wi-Fi 的名称。");
                return DecodeSsid(info.Ssid, (int)info.SsidLength);
            }
            finally { WlanFreeMemory(data); }
        }

        private static string DecodeSsid(byte[] bytes, int length)
        {
            try { return SsidEncoding.GetString(bytes, 0, length); }
            catch (DecoderFallbackException)
            {
                // Prefix alone exceeds the 32-octet limit of a real SSID.
                return "（非 UTF-8 编码的无线网络，SSID 字节）" + BitConverter.ToString(bytes, 0, length);
            }
        }

        private static bool IsConnected(InterfaceState state)
        {
            return state == InterfaceState.Connected || state == InterfaceState.AdHocNetworkFormed;
        }

        private static InvalidOperationException NetworkChanging()
        {
            return new InvalidOperationException("Wi-Fi 正在切换，连接稳定后将重新检测。");
        }

        private static void CheckStatus(int status)
        {
            if (status == 5)
                throw new UnauthorizedAccessException("Windows 拒绝读取 Wi-Fi 名称。请检查“设置 → 隐私和安全性 → 位置”中的位置服务和桌面应用访问权限。");
            if (status != 0)
                throw new Win32Exception(status);
        }
    }
}
