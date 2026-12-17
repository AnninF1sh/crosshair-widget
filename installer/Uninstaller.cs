using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace CrosshairWidget.Setup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool quiet = false;
            for (int i = 0; args != null && i < args.Length; i++)
            {
                string lower = (args[i] ?? "").Trim().ToLowerInvariant();
                if (lower == "/quiet" || lower == "/silent" || lower == "/q" || lower == "-q")
                    quiet = true;
            }

            string dir = InstallerCommon.GetInstalledDir();
            if (string.IsNullOrEmpty(dir))
            {
                try { dir = InstallerCommon.NormalizeDir(Path.GetDirectoryName(Application.ExecutablePath)); }
                catch { dir = ""; }
            }

            if (!quiet)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                DialogResult answer = MessageBox.Show(
                    "确定要卸载 CrosshairWidget 吗？\r\n\r\n" +
                    "将关闭正在运行的 CrosshairWidget，删除程序文件、桌面和开始菜单快捷方式以及应用列表登记。\r\n" +
                    "你的准星参数和自定义图片会保留在 %AppData%\\CrosshairWidget。",
                    "卸载 CrosshairWidget",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) return 0;
            }

            try
            {
                string selfPath = "";
                try { selfPath = InstallerCommon.NormalizeDir(Process.GetCurrentProcess().MainModule.FileName); }
                catch { selfPath = InstallerCommon.NormalizeDir(Application.ExecutablePath); }

                InstallerCommon.StopRunningApp();

                bool directoryValid = !string.IsNullOrEmpty(dir) && InstallerCommon.IsSafeUninstallDir(dir);
                if (directoryValid && Directory.Exists(dir))
                {
                    foreach (string file in Directory.GetFiles(dir))
                    {
                        if (!InstallerCommon.SamePath(file, selfPath))
                        {
                            try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                            try { File.Delete(file); } catch { }
                        }
                    }
                    foreach (string subdir in Directory.GetDirectories(dir))
                    {
                        try { Directory.Delete(subdir, true); } catch { }
                    }
                }

                InstallerCommon.RemoveShortcuts();
                InstallerCommon.RemoveUninstallRegistry();
                InstallerCommon.WriteLog("Uninstalled CrosshairWidget from " + dir);

                if (!quiet)
                {
                    string appData = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairWidget");
                    MessageBox.Show(
                        "CrosshairWidget 已卸载。\r\n\r\n个人设置和自定义图片仍保留在：\r\n" + appData,
                        "卸载完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                if (directoryValid && Directory.Exists(dir))
                    InstallerCommon.ScheduleDirectoryRemoval(dir);
                return 0;
            }
            catch (Exception ex)
            {
                InstallerCommon.WriteLog("Uninstall failed: " + ex);
                if (!quiet)
                {
                    MessageBox.Show(
                        "卸载时发生错误：\r\n" + ex.Message + "\r\n\r\n日志：" + InstallerCommon.LogPath,
                        "卸载 CrosshairWidget", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }
    }
}
