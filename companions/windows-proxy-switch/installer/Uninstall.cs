using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ProxySwitch
{
    internal static class UninstallProgram
    {
        private const string Title = "卸载热点代理开关";

        [STAThread]
        private static int Main()
        {
            Application.EnableVisualStyles();
            string directory = AppDomain.CurrentDomain.BaseDirectory;
            string arguments;
            using (var registration = Registry.CurrentUser.OpenSubKey(@"Software\ProxySwitch\Installer"))
            {
                arguments = registration == null ? null : BuildArguments(directory,
                    registration.GetValue("InstallDir") as string, registration.GetValue("ProductCode") as string);
            }

            if (arguments == null)
            {
                MessageBox.Show("找不到此目录对应的安装记录。请从 Windows 设置的「已安装的应用」卸载。",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }

            string appPath = Path.Combine(directory, "ProxySwitch.exe");
            if (IsAppRunning(appPath))
            {
                MessageBox.Show("请先右键任务栏托盘里的「热点代理开关」图标，选择「退出」，然后重新打开卸载程序。",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }

            if (MessageBox.Show("确定卸载热点代理开关吗？\n\n卸载会移除程序和它的登录自启。当时的 Windows 代理状态会保留。",
                Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return 0;

            try
            {
                var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), arguments);
                startInfo.UseShellExecute = false;
                using (Process installer = Process.Start(startInfo)) { }
            }
            catch (Win32Exception)
            {
                MessageBox.Show("无法启动 Windows Installer。请从 Windows 设置的「已安装的应用」重试。",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            try { LoginStartup.RemoveForExecutable(appPath); }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return 0;
        }

        internal static string BuildArguments(string directory, string registeredDirectory, string productCode)
        {
            var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
            Guid id;
            if (String.IsNullOrEmpty(registeredDirectory) ||
                !String.Equals(directory.TrimEnd(separators), registeredDirectory.TrimEnd(separators), StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(productCode, "B", out id) || id == Guid.Empty)
                return null;

            return "/x " + id.ToString("B").ToUpperInvariant() + " /qb! /norestart";
        }

        private static bool IsAppRunning(string appPath)
        {
            bool running = false;
            foreach (Process process in Process.GetProcessesByName("ProxySwitch"))
            {
                using (process)
                {
                    try
                    {
                        if (String.Equals(process.MainModule.FileName, appPath, StringComparison.OrdinalIgnoreCase))
                            running = true;
                    }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                }
            }
            return running;
        }
    }
}
