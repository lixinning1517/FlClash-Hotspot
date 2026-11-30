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

        internal static SwitchResult Apply(IProxySettings settings, bool? desired)
        {
            ProxySnapshot before = settings.Read();
            bool enabled = (before.Flags & Manual) != 0;
            bool target = desired ?? !enabled;
            if (target == enabled)
                return new SwitchResult(before, false, null);
            if (target && String.IsNullOrWhiteSpace(before.Server))
                return new SwitchResult(before, true, "请先在 Windows 代理设置中填写地址和端口。");

            int flags = target ? before.Flags | Manual : before.Flags & ~Manual;
            settings.WriteFlags(flags == 0 ? Direct : flags);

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
            if (((after.Flags & Manual) != 0) != target)
                notice = "Windows 当前的开关与所选状态不同，请检查系统设置或正在管理代理的程序。";
            return new SwitchResult(after, false, notice);
        }
    }
}
