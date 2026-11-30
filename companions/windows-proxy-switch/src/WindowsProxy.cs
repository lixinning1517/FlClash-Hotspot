using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ProxySwitch
{
    internal sealed class ProxySnapshot
    {
        public readonly int Flags;
        public readonly string Server;

        public ProxySnapshot(int flags, string server)
        {
            Flags = flags;
            Server = server ?? String.Empty;
        }
    }

    internal interface IProxySettings
    {
        ProxySnapshot Read();
        void Write(int flags, string server);
        void NotifyChanged();
    }

    internal sealed class WindowsProxy : IProxySettings
    {
        private const int PerConnectionOptions = 75;
        private const int ConnectionFlags = 1;
        private const int ProxyServer = 2;
        private const int ConnectionFlagsUi = 10;
        private const int SettingsChanged = 39;
        private const int Refresh = 37;

        // FILETIME in the native union occupies two DWORDs, even on x86.
        [StructLayout(LayoutKind.Explicit, Size = 8)]
        private struct OptionValue
        {
            [FieldOffset(0)] public int Number;
            [FieldOffset(0)] public IntPtr Pointer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ConnectionOption
        {
            public int Id;
            public OptionValue Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OptionList
        {
            public int Size;
            public IntPtr ConnectionName;
            public int Count;
            public int OptionError;
            public IntPtr Options;
        }

        [DllImport("wininet.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool InternetQueryOptionW(IntPtr handle, int option, ref OptionList list, ref int length);

        [DllImport("wininet.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool InternetSetOptionW(IntPtr handle, int option, ref OptionList list, int length);

        [DllImport("wininet.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool InternetSetOptionW(IntPtr handle, int option, IntPtr buffer, int length);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr GlobalFree(IntPtr memory);

        public ProxySnapshot Read()
        {
            try
            {
                return Read(ConnectionFlagsUi);
            }
            catch (Win32Exception)
            {
                // Windows documents FLAGS as the fallback when FLAGS_UI cannot be queried.
                return Read(ConnectionFlags);
            }
        }

        private static ProxySnapshot Read(int flagOption)
        {
            ConnectionOption[] options = new ConnectionOption[2];
            options[0].Id = flagOption;
            options[1].Id = ProxyServer;
            try
            {
                ApplyOptions(options, false);
                return new ProxySnapshot(options[0].Value.Number, Marshal.PtrToStringUni(options[1].Value.Pointer));
            }
            finally
            {
                // WinINet allocates strings returned by the per-connection query.
                if (options[1].Value.Pointer != IntPtr.Zero)
                    GlobalFree(options[1].Value.Pointer);
            }
        }

        public void Write(int flags, string server)
        {
            const string proxyPolicy = @"\Software\Policies\Microsoft\Internet Explorer\Control Panel";
            const string internetPolicy = @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\CurrentVersion\Internet Settings";
            if (Object.Equals(Registry.GetValue(internetPolicy, "ProxySettingsPerUser", null), 0))
                throw new InvalidOperationException("管理员已将代理设置为整台电脑共用，无法只修改当前用户的代理。");
            if (Object.Equals(Registry.GetValue("HKEY_CURRENT_USER" + proxyPolicy, "Proxy", null), 1) ||
                Object.Equals(Registry.GetValue("HKEY_LOCAL_MACHINE" + proxyPolicy, "Proxy", null), 1))
                throw new InvalidOperationException("管理员已限制更改代理设置。");

            ConnectionOption[] options = new ConnectionOption[server == null ? 1 : 2];
            options[0].Id = ConnectionFlags;
            options[0].Value.Number = flags;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                if (server != null)
                {
                    buffer = Marshal.StringToHGlobalUni(server);
                    options[1].Id = ProxyServer;
                    options[1].Value.Pointer = buffer;
                }
                ApplyOptions(options, true);
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }

        private static void ApplyOptions(ConnectionOption[] options, bool write)
        {
            GCHandle pin = GCHandle.Alloc(options, GCHandleType.Pinned);
            try
            {
                int length = Marshal.SizeOf(typeof(OptionList));
                OptionList list = new OptionList();
                list.Size = length;
                list.ConnectionName = IntPtr.Zero; // The default LAN connection.
                list.Count = options.Length;
                list.Options = pin.AddrOfPinnedObject();

                bool ok = write
                    ? InternetSetOptionW(IntPtr.Zero, PerConnectionOptions, ref list, length)
                    : InternetQueryOptionW(IntPtr.Zero, PerConnectionOptions, ref list, ref length);
                if (!ok)
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                pin.Free();
            }
        }

        public void NotifyChanged()
        {
            bool announced = InternetSetOptionW(IntPtr.Zero, SettingsChanged, IntPtr.Zero, 0);
            int announceError = Marshal.GetLastWin32Error();
            bool refreshed = InternetSetOptionW(IntPtr.Zero, Refresh, IntPtr.Zero, 0);
            int refreshError = Marshal.GetLastWin32Error();
            if (!announced || !refreshed)
                throw new Win32Exception(!announced ? announceError : refreshError);
        }
    }
}
