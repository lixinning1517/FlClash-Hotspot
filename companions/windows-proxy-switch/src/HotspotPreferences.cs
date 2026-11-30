using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace ProxySwitch
{
    internal sealed class HotspotPreferences
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        internal string Ssid = String.Empty;
        internal bool Enabled;

        private static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ProxySwitch", "hotspot.conf");
            }
        }

        internal static HotspotPreferences Load()
        {
            return LoadFrom(FilePath);
        }

        private static HotspotPreferences LoadFrom(string path)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(file, Utf8, false))
                {
                    string enabled = reader.ReadLine();
                    string ssid = reader.ReadLine();
                    if ((enabled != "enabled=0" && enabled != "enabled=1") ||
                        ssid == null || !ssid.StartsWith("ssid64=", StringComparison.Ordinal) ||
                        reader.ReadLine() != null)
                        throw new FormatException();
                    return new HotspotPreferences
                    {
                        Enabled = enabled == "enabled=1",
                        Ssid = Utf8.GetString(Convert.FromBase64String(ssid.Substring("ssid64=".Length)))
                    };
                }
            }
            catch (FileNotFoundException) { return new HotspotPreferences(); }
            catch (DirectoryNotFoundException) { return new HotspotPreferences(); }
            catch (FormatException ex) { throw CorruptFile(path, ex); }
            catch (DecoderFallbackException ex) { throw CorruptFile(path, ex); }
        }

        private static InvalidDataException CorruptFile(string path, Exception cause)
        {
            return new InvalidDataException("热点配置文件已损坏。移走该文件后，重新启动可恢复默认设置。文件位置为 " + path, cause);
        }

        internal void Save()
        {
            SaveTo(FilePath);
        }

        private void SaveTo(string path)
        {
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, Utf8))
                {
                    writer.WriteLine(Enabled ? "enabled=1" : "enabled=0");
                    // Base64 preserves leading spaces, line breaks and other SSID characters exactly.
                    writer.WriteLine("ssid64=" + Convert.ToBase64String(Utf8.GetBytes(Ssid ?? String.Empty)));
                    writer.Flush();
                    file.Flush(true);
                }
                try
                {
                    File.Move(temp, path);
                }
                catch (IOException)
                {
                    if (!File.Exists(path))
                        throw;
                    File.Replace(temp, path, null);
                }
            }
            finally
            {
                File.Delete(temp);
            }
        }
    }

    internal static class LoginStartup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ProxySwitch";

        private static string Command
        {
            get { return "\"" + Path.GetFullPath(typeof(LoginStartup).Assembly.Location) + "\" --background"; }
        }

        internal static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string value = key == null ? null : key.GetValue(ValueName) as string;
                return String.Equals(value, Command, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.SetValue(ValueName, Command, RegistryValueKind.String);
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
    }
}
