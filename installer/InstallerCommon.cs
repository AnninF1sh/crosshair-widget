using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairWidget.Setup
{
    internal static class InstallerCommon
    {
        public const string ProductName = "CrosshairWidget";
        public const string DisplayName = "CrosshairWidget 屏幕准星";
        public const string Publisher = "AnninF1sh";
        public const string AppExe = "CrosshairWidget.exe";
        public const string UninstallExe = "Uninstall.exe";
        public const string MarkerFile = "install.json";
        public const string RegistryKeyName = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CrosshairWidget";
        public const string RepoUrl = "https://github.com/AnninF1sh/crosshair-widget";
        public const string ShowEventName = "CrosshairWidget.Show.v1";
        public const string ExitEventName = "CrosshairWidget.Exit.v1";

        public static string Version
        {
            get
            {
                System.Version v = typeof(InstallerCommon).Assembly.GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        public static string DefaultInstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    ProductName);
            }
        }

        public static string DesktopLinkPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ProductName + ".lnk"); }
        }

        public static string StartMenuLinkPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName + ".lnk"); }
        }

        public static string LogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    ProductName, "install.log");
            }
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static string NormalizeDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            string text = dir.Trim().Trim('"');
            string full = Path.GetFullPath(text);
            if (full.Length > 3)
                full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full;
        }

        public static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(NormalizeDir(a), NormalizeDir(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>拒绝盘符根目录、Windows 目录和 Program Files 根本身，避免任何破坏性误操作。</summary>
        public static bool IsSafeTarget(string dir)
        {
            string full;
            try { full = NormalizeDir(dir); }
            catch { return false; }
            if (string.IsNullOrEmpty(full)) return false;
            string root = Path.GetPathRoot(full);
            if (SamePath(full, root)) return false;
            if (SamePath(full, Environment.GetFolderPath(Environment.SpecialFolder.Windows))) return false;
            if (SamePath(full, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))) return false;
            if (SamePath(full, Environment.GetFolderPath(Environment.SpecialFolder.System))) return false;
            return true;
        }

        public static bool IsOurDirectory(string dir)
        {
            try
            {
                if (File.Exists(Path.Combine(dir, MarkerFile))) return true;
                if (File.Exists(Path.Combine(dir, AppExe)) && File.Exists(Path.Combine(dir, UninstallExe))) return true;
            }
            catch { }
            return false;
        }

        public static bool IsEmptyOrOurDirectory(string dir)
        {
            string full = NormalizeDir(dir);
            if (!Directory.Exists(full)) return true;
            if (IsOurDirectory(full)) return true;
            try
            {
                return Directory.GetFileSystemEntries(full).Length == 0;
            }
            catch
            {
                return false;
            }
        }

        public static string GetInstalledDir()
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(RegistryKeyName, false))
                {
                    if (key == null) return null;
                    string value = key.GetValue("InstallLocation") as string;
                    if (string.IsNullOrWhiteSpace(value)) return null;
                    return NormalizeDir(value);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 先通过命名事件让程序保存配置并自行退出；若旧版本没有事件通道，再结束残留进程。
        /// </summary>
        public static void StopRunningApp()
        {
            try
            {
                using (EventWaitHandle exitEvent = EventWaitHandle.OpenExisting(ExitEventName))
                {
                    exitEvent.Set();
                }
            }
            catch { }

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(6000);
            while (DateTime.UtcNow < deadline)
            {
                Process[] running = SafeGetProcesses();
                if (running.Length == 0) return;
                DisposeProcesses(running);
                Thread.Sleep(120);
            }

            Process[] leftovers = SafeGetProcesses();
            for (int i = 0; i < leftovers.Length; i++)
            {
                try
                {
                    leftovers[i].Kill();
                    leftovers[i].WaitForExit(2500);
                }
                catch { }
                finally { try { leftovers[i].Dispose(); } catch { } }
            }
        }

        private static Process[] SafeGetProcesses()
        {
            try { return Process.GetProcessesByName(ProductName); }
            catch { return new Process[0]; }
        }

        private static void DisposeProcesses(Process[] processes)
        {
            for (int i = 0; i < processes.Length; i++)
            {
                try { processes[i].Dispose(); } catch { }
            }
        }

        public static void WriteLog(string message)
        {
            try
            {
                string dir = Path.GetDirectoryName(LogPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }

        public static void CreateShortcut(string linkPath, string targetPath, string workingDir, string description)
        {
            string parent = Path.GetDirectoryName(linkPath);
            if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("系统缺少 WScript.Shell，无法创建快捷方式。");
            object shell = null;
            object shortcut = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell,
                    new object[] { linkPath });
                Type shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, new object[0]);
            }
            finally
            {
                if (shortcut != null) { try { Marshal.FinalReleaseComObject(shortcut); } catch { } }
                if (shell != null) { try { Marshal.FinalReleaseComObject(shell); } catch { } }
            }
        }

        public static void CreateShortcuts(string installDir)
        {
            string target = Path.Combine(installDir, AppExe);
            CreateShortcut(DesktopLinkPath, target, installDir, DisplayName + " - 打开设置面板");
            CreateShortcut(StartMenuLinkPath, target, installDir, DisplayName + " - 打开设置面板");
        }

        public static void RemoveShortcuts()
        {
            DeleteFileQuietly(DesktopLinkPath);
            DeleteFileQuietly(StartMenuLinkPath);
            try
            {
                DeleteFileQuietly(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), ProductName + ".lnk"));
                DeleteFileQuietly(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), ProductName + ".lnk"));
            }
            catch { }
        }

        private static void DeleteFileQuietly(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { }
        }

        public static void WriteUninstallRegistry(string installDir, string version)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = baseKey.CreateSubKey(RegistryKeyName))
            {
                if (key == null) throw new InvalidOperationException("无法写入卸载注册表项。");
                string uninstall = "\"" + Path.Combine(installDir, UninstallExe) + "\"";
                key.SetValue("DisplayName", DisplayName, RegistryValueKind.String);
                key.SetValue("DisplayVersion", version, RegistryValueKind.String);
                key.SetValue("Publisher", Publisher, RegistryValueKind.String);
                key.SetValue("DisplayIcon", Path.Combine(installDir, AppExe) + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("UninstallString", uninstall, RegistryValueKind.String);
                key.SetValue("QuietUninstallString", uninstall + " /quiet", RegistryValueKind.String);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("URLInfoAbout", RepoUrl, RegistryValueKind.String);
                key.SetValue("Comments", "Windows 屏幕准星工具：常驻托盘、透明置顶、参数化设计器与自定义图片。", RegistryValueKind.String);
                key.SetValue("EstimatedSize", Math.Max(1, GetDirectorySizeKb(installDir)), RegistryValueKind.DWord);
            }
        }

        public static void RemoveUninstallRegistry()
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                {
                    baseKey.DeleteSubKeyTree(RegistryKeyName, false);
                }
            }
            catch { }
        }

        private static int GetDirectorySizeKb(string dir)
        {
            long bytes = 0;
            try
            {
                string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    try { bytes += new FileInfo(files[i]).Length; } catch { }
                }
            }
            catch { }
            return (int)Math.Ceiling(bytes / 1024.0);
        }

        public static void WriteMarker(string installDir, string version)
        {
            string json =
                "{\r\n" +
                "  \"product\": \"" + ProductName + "\",\r\n" +
                "  \"version\": \"" + version + "\",\r\n" +
                "  \"architecture\": \"anycpu\",\r\n" +
                "  \"installedAtUtc\": \"" + DateTime.UtcNow.ToString("o") + "\"\r\n" +
                "}\r\n";
            File.WriteAllText(Path.Combine(installDir, MarkerFile), json, new UTF8Encoding(false));
        }

        public static void LaunchApp(string installDir)
        {
            string exe = Path.Combine(installDir, AppExe);
            if (!File.Exists(exe)) throw new FileNotFoundException("找不到已安装的 CrosshairWidget.exe。", exe);
            ProcessStartInfo psi = new ProcessStartInfo(exe);
            psi.WorkingDirectory = installDir;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        /// <summary>
        /// 卸载程序退出后，由独立的 PowerShell 进程重试删除安装目录（正在运行的 exe 无法删除自己）。
        /// </summary>
        public static void ScheduleDirectoryRemoval(string dir)
        {
            string full = NormalizeDir(dir);
            string escaped = full.Replace("'", "''");
            string script =
                "Start-Sleep -Milliseconds 900; " +
                "for ($i = 0; $i -lt 60; $i++) { " +
                "if (-not (Test-Path -LiteralPath '" + escaped + "')) { break }; " +
                "Remove-Item -LiteralPath '" + escaped + "' -Recurse -Force -ErrorAction SilentlyContinue; " +
                "if (-not (Test-Path -LiteralPath '" + escaped + "')) { break }; " +
                "Start-Sleep -Milliseconds 500 }";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            ProcessStartInfo psi = new ProcessStartInfo(
                "powershell.exe",
                "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand " + encoded);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            Process.Start(psi);
        }

        public static bool IsSafeUninstallDir(string dir)
        {
            try
            {
                string full = NormalizeDir(dir);
                if (!IsSafeTarget(full)) return false;
                if (!Directory.Exists(full)) return true;
                if (IsOurDirectory(full)) return true;
                string running = NormalizeDir(Path.GetDirectoryName(Application.ExecutablePath));
                return SamePath(full, running);
            }
            catch
            {
                return false;
            }
        }
    }
}
