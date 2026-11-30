using System;
using System.ComponentModel;

namespace ProxySwitch
{
    internal sealed class SwitchResult
    {
        internal readonly ProxySnapshot State;
        internal readonly bool NeedsAddress;
        internal readonly string Notice;

        internal SwitchResult(ProxySnapshot state, bool needsAddress, string notice)
        {
            State = state;
            NeedsAddress = needsAddress;
            Notice = notice;
        }
    }

    internal static class ProxyOperations
    {
        internal const int Direct = 1;
        internal const int Manual = 2;
        internal const int AutomaticScript = 4;
        internal const int AutomaticDetection = 8;

        internal static bool UsesEndpoint(ProxySnapshot state, ProxyEndpoint endpoint)
        {
            return endpoint != null && (state.Flags & Manual) != 0 &&
                String.Equals(state.Server.Trim(), endpoint.Server, StringComparison.OrdinalIgnoreCase);
        }

        internal static SwitchResult Apply(IProxySettings settings, ProxyEndpoint endpoint, bool? desired)
        {
            ProxySnapshot before = settings.Read();
            bool enabled = UsesEndpoint(before, endpoint);
            bool target = desired ?? !enabled;
            if (target == enabled)
                return new SwitchResult(before, false, null);
            if (target && endpoint == null)
                return new SwitchResult(before, true, "请先填写手机代理 IP 和端口。");

            int flags = target ? before.Flags | Manual : before.Flags & ~Manual;
            settings.Write(flags == 0 ? Direct : flags, target ? endpoint.Server : null);

            string notice = null;
            try
            {
                settings.NotifyChanged();
            }
            catch (Win32Exception ex)
            {
                notice = "开关已写入，部分应用可能需要重新打开。" + ex.Message;
            }

            ProxySnapshot after;
            try
            {
                after = settings.Read();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Windows 已接受更改，暂时无法确认开关状态。" + ex.Message, ex);
            }
            if (UsesEndpoint(after, endpoint) != target)
                notice = "Windows 未采用选定的热点代理状态。请检查 Windows 代理设置。";
            return new SwitchResult(after, false, notice);
        }
    }
}
