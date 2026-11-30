using System;
using System.IO;
using System.Text;

namespace ProxySwitch
{
    internal sealed class HotspotPreferences
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        internal string Ssid = String.Empty;
        internal bool Enabled;
        internal ProxyEndpoint Endpoint;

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

        internal static HotspotPreferences LoadFrom(string path)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(file, Utf8, false))
                {
                    string enabled = reader.ReadLine();
                    string ssid = reader.ReadLine();
                    string address = reader.ReadLine();
                    ProxyEndpoint endpoint = null;
                    if ((enabled != "enabled=0" && enabled != "enabled=1") ||
                        ssid == null || !ssid.StartsWith("ssid64=", StringComparison.Ordinal))
                        throw new FormatException();
                    if (address != null && (!address.StartsWith("address=", StringComparison.Ordinal) ||
                        !ProxyEndpoint.TryCreate(address.Substring("address=".Length), reader.ReadLine(), out endpoint) ||
                        reader.ReadLine() != null))
                        throw new FormatException();
                    string hotspot = Utf8.GetString(Convert.FromBase64String(ssid.Substring("ssid64=".Length)));
                    return new HotspotPreferences
                    {
                        Enabled = enabled == "enabled=1" && endpoint != null && hotspot.Length != 0,
                        Ssid = hotspot,
                        Endpoint = endpoint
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

        internal void SaveTo(string path)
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
                    if (Endpoint != null)
                    {
                        writer.WriteLine("address=" + Endpoint.Address);
                        writer.WriteLine(Endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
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

}
