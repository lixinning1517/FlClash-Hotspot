using System;
using System.IO;
using Microsoft.Win32;

namespace ProxySwitch
{
    internal static class LoginStartup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ProxySwitch";

        private static string CommandFor(string executable)
        {
            return "\"" + Path.GetFullPath(executable) + "\" --background";
        }

        internal static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string value = key == null ? null : key.GetValue(ValueName) as string;
                return String.Equals(value, CommandFor(typeof(LoginStartup).Assembly.Location), StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.SetValue(ValueName, CommandFor(typeof(LoginStartup).Assembly.Location), RegistryValueKind.String);
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null)
                        key.DeleteValue(ValueName, false);
                }
            }
        }

        internal static void RemoveForExecutable(string executable)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key != null && String.Equals(key.GetValue(ValueName) as string, CommandFor(executable),
                    StringComparison.OrdinalIgnoreCase))
                    key.DeleteValue(ValueName, false);
            }
        }
    }
}
