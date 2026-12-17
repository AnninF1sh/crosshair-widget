using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairWidget.Setup
{
    internal sealed class SetupOptions
    {
        public string InstallDir;
        public bool CreateDesktopShortcut;
        public bool CreateStartMenuShortcut;
        public bool LaunchAfterInstall;
        public bool IsUpdate;
    }

    internal static class SetupEngine
    {
        private const string PayloadResourceName = "CrosshairWidget.Setup.payload.zip";

        public static SetupOptions Prepare(string requestedDir)
        {
            string existing = InstallerCommon.GetInstalledDir();
            string dir;
            if (!string.IsNullOrWhiteSpace(requestedDir))
                dir = InstallerCommon.NormalizeDir(requestedDir);
            else if (!string.IsNullOrEmpty(existing))
                dir = existing;
            else
                dir = InstallerCommon.DefaultInstallDir;

            if (!InstallerCommon.IsSafeTarget(dir))
                throw new InvalidOperationException("安装位置无效。请选择一个专用的程序文件夹，不要选择磁盘根目录或 Windows 系统目录。");
            if (!InstallerCommon.IsEmptyOrOurDirectory(dir))
                throw new InvalidOperationException("安装目录不为空，并且不是 CrosshairWidget 的安装目录：\r\n" + dir +
                    "\r\n\r\n请选择一个新文件夹或空文件夹。");

            bool isUpdate = InstallerCommon.IsOurDirectory(dir) ||
                (!string.IsNullOrEmpty(existing) && InstallerCommon.SamePath(dir, existing));
            SetupOptions options = new SetupOptions();
            options.InstallDir = dir;
            options.IsUpdate = isUpdate;
            if (isUpdate)
            {
                // 更新时保留用户现有的快捷方式选择，不强行把已删掉的图标装回来。
                options.CreateDesktopShortcut = File.Exists(InstallerCommon.DesktopLinkPath);
                options.CreateStartMenuShortcut = File.Exists(InstallerCommon.StartMenuLinkPath);
            }
            else
            {
                options.CreateDesktopShortcut = true;
                options.CreateStartMenuShortcut = true;
            }
            options.LaunchAfterInstall = false;
            return options;
        }

        public static void Install(SetupOptions options, Action<int, string> progress)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (!InstallerCommon.IsAdministrator())
                throw new InvalidOperationException("安装和更新 CrosshairWidget 需要管理员权限。");
            string dir = InstallerCommon.NormalizeDir(options.InstallDir);
            if (!InstallerCommon.IsSafeTarget(dir))
                throw new InvalidOperationException("安装位置无效。");
            if (!InstallerCommon.IsEmptyOrOurDirectory(dir))
                throw new InvalidOperationException("安装目录不为空，并且不是 CrosshairWidget 的安装目录：\r\n" + dir);

            Report(progress, 5, "正在关闭正在运行的 CrosshairWidget…");
            InstallerCommon.StopRunningApp();

            Report(progress, 20, options.IsUpdate ? "正在更新程序文件…" : "正在安装程序文件…");
            ExtractPayload(dir);
            InstallerCommon.WriteMarker(dir, InstallerCommon.Version);

            string exePath = Path.Combine(dir, InstallerCommon.AppExe);
            string uninstallPath = Path.Combine(dir, InstallerCommon.UninstallExe);
            if (!File.Exists(exePath)) throw new IOException("安装后找不到 CrosshairWidget.exe。");
            if (!File.Exists(uninstallPath)) throw new IOException("安装包中缺少卸载程序。");

            Report(progress, 62, "正在创建桌面和开始菜单快捷方式…");
            string workingDir = dir;
            if (options.CreateDesktopShortcut)
                InstallerCommon.CreateShortcut(InstallerCommon.DesktopLinkPath, exePath, workingDir, InstallerCommon.DisplayName);
            else
                DeleteFileQuietly(InstallerCommon.DesktopLinkPath);

            if (options.CreateStartMenuShortcut)
                InstallerCommon.CreateShortcut(InstallerCommon.StartMenuLinkPath, exePath, workingDir, InstallerCommon.DisplayName);
            else
                DeleteFileQuietly(InstallerCommon.StartMenuLinkPath);

            Report(progress, 82, "正在注册到 Windows 应用列表…");
            InstallerCommon.WriteUninstallRegistry(dir, InstallerCommon.Version);

            Report(progress, 100, "安装完成");
            InstallerCommon.WriteLog("Installed " + InstallerCommon.ProductName + " " + InstallerCommon.Version +
                " to " + dir + " (update=" + options.IsUpdate +
                ", desktop=" + options.CreateDesktopShortcut +
                ", startMenu=" + options.CreateStartMenuShortcut + ")");
        }

        private static void Report(Action<int, string> progress, int percent, string status)
        {
            if (progress != null) progress(percent, status);
        }

        private static void DeleteFileQuietly(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void ExtractPayload(string installDir)
        {
            if (!Directory.Exists(installDir)) Directory.CreateDirectory(installDir);
            string root = InstallerCommon.NormalizeDir(installDir) + Path.DirectorySeparatorChar;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("安装程序缺少内置的程序文件包，请重新下载安装程序。");
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        if (relative.Length == 0) continue;
                        string destination = Path.GetFullPath(Path.Combine(installDir, relative));
                        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("安装包包含不安全的路径。");
                        if (relative.EndsWith("\\"))
                        {
                            Directory.CreateDirectory(destination);
                            continue;
                        }
                        string parent = Path.GetDirectoryName(destination);
                        if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
                        if (File.Exists(destination))
                        {
                            try { File.SetAttributes(destination, FileAttributes.Normal); } catch { }
                        }
                        using (Stream input = entry.Open())
                        using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            input.CopyTo(output);
                        }
                    }
                }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool quiet = false;
            bool restart = false;
            string dir = null;
            for (int i = 0; args != null && i < args.Length; i++)
            {
                string arg = (args[i] ?? "").Trim();
                string lower = arg.ToLowerInvariant();
                if (lower == "/quiet" || lower == "/silent" || lower == "/q" || lower == "-q")
                    quiet = true;
                else if (lower == "/restart" || lower == "--restart")
                    restart = true;
                else if (lower.StartsWith("/dir=") || lower.StartsWith("--dir="))
                    dir = arg.Substring(arg.IndexOf('=') + 1).Trim().Trim('"');
            }

            if (quiet)
            {
                try
                {
                    SetupOptions options = SetupEngine.Prepare(dir);
                    SetupEngine.Install(options, null);
                    if (restart) InstallerCommon.LaunchApp(options.InstallDir);
                    return 0;
                }
                catch (Exception ex)
                {
                    InstallerCommon.WriteLog("Silent setup failed: " + ex);
                    return 1;
                }
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                SetupForm form = new SetupForm(dir, restart);
                Application.Run(form);
                return Environment.ExitCode;
            }
            catch (Exception ex)
            {
                InstallerCommon.WriteLog("Setup UI failed: " + ex);
                MessageBox.Show("无法启动安装程序：\r\n" + ex.Message + "\r\n\r\n日志：" + InstallerCommon.LogPath,
                    InstallerCommon.ProductName + " 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }

    internal sealed class SetupForm : Form
    {
        private static readonly Color Bg = Color.FromArgb(30, 30, 30);
        private static readonly Color BgHeader = Color.FromArgb(22, 22, 22);
        private static readonly Color InputBg = Color.FromArgb(44, 44, 44);
        private static readonly Color Fg = Color.FromArgb(230, 230, 230);
        private static readonly Color FgDim = Color.FromArgb(150, 150, 150);
        private static readonly Color Accent = Color.FromArgb(76, 194, 255);
        private static readonly Color Line = Color.FromArgb(58, 58, 58);

        private readonly TextBox _txtDir = new TextBox();
        private readonly Button _btnBrowse = new Button();
        private readonly CheckBox _chkDesktop = new CheckBox();
        private readonly CheckBox _chkStartMenu = new CheckBox();
        private readonly CheckBox _chkLaunch = new CheckBox();
        private readonly Button _btnInstall = new Button();
        private readonly Button _btnCancel = new Button();
        private readonly Label _status = new Label();
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly bool _restartAfter;
        private bool _installing;

        public SetupForm(string initialDir, bool restartAfter)
        {
            _restartAfter = restartAfter;
            Text = "CrosshairWidget 安装程序";
            ClientSize = new Size(640, 552);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            DoubleBuffered = true;
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) Icon = exeIcon;
            }
            catch { }

            BuildUi();

            string existing = InstallerCommon.GetInstalledDir();
            string dir = !string.IsNullOrWhiteSpace(initialDir)
                ? initialDir
                : (!string.IsNullOrEmpty(existing) ? existing : InstallerCommon.DefaultInstallDir);
            _txtDir.Text = dir;
            bool isUpdate = InstallerCommon.IsOurDirectory(dir) ||
                (!string.IsNullOrEmpty(existing) && InstallerCommon.SamePath(dir, existing));
            if (isUpdate)
            {
                _chkDesktop.Checked = File.Exists(InstallerCommon.DesktopLinkPath);
                _chkStartMenu.Checked = File.Exists(InstallerCommon.StartMenuLinkPath);
            }
            else
            {
                _chkDesktop.Checked = true;
                _chkStartMenu.Checked = true;
            }
            _chkLaunch.Checked = true;
        }

        private void BuildUi()
        {
            Panel header = new Panel();
            header.Location = new Point(0, 0);
            header.Size = new Size(640, 112);
            header.BackColor = BgHeader;
            Controls.Add(header);

            Label title = new Label();
            title.Text = "CrosshairWidget";
            title.Font = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold);
            title.ForeColor = Fg;
            title.AutoSize = true;
            title.Location = new Point(32, 20);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "屏幕准星 · 正式安装程序";
            subtitle.Font = new Font("Microsoft YaHei UI", 10f);
            subtitle.ForeColor = Accent;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(35, 68);
            header.Controls.Add(subtitle);

            Label version = new Label();
            version.Text = "v" + InstallerCommon.Version;
            version.Font = new Font("Microsoft YaHei UI", 10f);
            version.ForeColor = FgDim;
            version.AutoSize = true;
            version.Location = new Point(542, 30);
            header.Controls.Add(version);

            Panel accentLine = new Panel();
            accentLine.Location = new Point(34, 106);
            accentLine.Size = new Size(572, 1);
            accentLine.BackColor = Line;
            header.Controls.Add(accentLine);

            Label intro = new Label();
            intro.Text = "将 CrosshairWidget 安装到本机。安装完成后，可直接从桌面或开始菜单打开，\r\n并在设置面板里一键检查更新。";
            intro.ForeColor = FgDim;
            intro.AutoSize = false;
            intro.Location = new Point(34, 132);
            intro.Size = new Size(572, 42);
            Controls.Add(intro);

            Label dirLabel = new Label();
            dirLabel.Text = "安装位置";
            dirLabel.ForeColor = Accent;
            dirLabel.AutoSize = true;
            dirLabel.Location = new Point(34, 186);
            Controls.Add(dirLabel);

            _txtDir.Location = new Point(34, 212);
            _txtDir.Size = new Size(472, 30);
            _txtDir.BackColor = InputBg;
            _txtDir.ForeColor = Fg;
            _txtDir.BorderStyle = BorderStyle.FixedSingle;
            _txtDir.Font = new Font("Microsoft YaHei UI", 10f);
            Controls.Add(_txtDir);

            _btnBrowse.Text = "浏览…";
            _btnBrowse.Location = new Point(516, 211);
            _btnBrowse.Size = new Size(90, 32);
            StyleSecondaryButton(_btnBrowse);
            _btnBrowse.Click += OnBrowse;
            Controls.Add(_btnBrowse);

            Label hint = new Label();
            hint.Text = "建议使用默认位置（Program Files），安装与更新需要管理员权限。个人设置不会被覆盖。";
            hint.ForeColor = FgDim;
            hint.Font = new Font("Microsoft YaHei UI", 8.5f);
            hint.AutoSize = false;
            hint.Location = new Point(34, 252);
            hint.Size = new Size(572, 22);
            Controls.Add(hint);

            StyleCheck(_chkDesktop, "在桌面创建快捷方式", 292);
            StyleCheck(_chkStartMenu, "在开始菜单创建快捷方式", 324);
            StyleCheck(_chkLaunch, "安装完成后启动 CrosshairWidget", 356);
            Controls.Add(_chkDesktop);
            Controls.Add(_chkStartMenu);
            Controls.Add(_chkLaunch);

            Panel line = new Panel();
            line.Location = new Point(34, 398);
            line.Size = new Size(572, 1);
            line.BackColor = Line;
            Controls.Add(line);

            Label notes = new Label();
            notes.Text = "配置和自定义图片保存在 %AppData%\\CrosshairWidget，更新或卸载时不会删除。\r\n以后可以在 Windows「设置 → 应用 → 已安装的应用」中卸载 CrosshairWidget。";
            notes.ForeColor = FgDim;
            notes.Font = new Font("Microsoft YaHei UI", 8.5f);
            notes.AutoSize = false;
            notes.Location = new Point(34, 410);
            notes.Size = new Size(572, 42);
            Controls.Add(notes);

            _status.Text = "准备就绪";
            _status.ForeColor = FgDim;
            _status.Font = new Font("Microsoft YaHei UI", 8.5f);
            _status.AutoSize = false;
            _status.Location = new Point(34, 458);
            _status.Size = new Size(572, 20);
            Controls.Add(_status);

            _progress.Location = new Point(34, 482);
            _progress.Size = new Size(572, 8);
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Visible = false;
            Controls.Add(_progress);

            _btnCancel.Text = "取消";
            _btnCancel.Location = new Point(486, 500);
            _btnCancel.Size = new Size(120, 34);
            StyleSecondaryButton(_btnCancel);
            _btnCancel.Click += delegate { Close(); };
            Controls.Add(_btnCancel);

            _btnInstall.Text = "安装";
            _btnInstall.Location = new Point(356, 500);
            _btnInstall.Size = new Size(120, 34);
            _btnInstall.FlatStyle = FlatStyle.Flat;
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.BackColor = Accent;
            _btnInstall.ForeColor = Color.FromArgb(15, 25, 32);
            _btnInstall.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _btnInstall.Cursor = Cursors.Hand;
            _btnInstall.UseVisualStyleBackColor = false;
            _btnInstall.Click += OnInstall;
            Controls.Add(_btnInstall);

            AcceptButton = _btnInstall;
            CancelButton = _btnCancel;
        }

        private void StyleCheck(CheckBox check, string text, int y)
        {
            check.Text = text;
            check.Location = new Point(34, y);
            check.Size = new Size(560, 24);
            check.ForeColor = Fg;
            check.BackColor = Color.Transparent;
            check.Font = new Font("Microsoft YaHei UI", 9.5f);
            check.FlatStyle = FlatStyle.Standard;
        }

        private static void StyleSecondaryButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(76, 76, 76);
            button.FlatAppearance.BorderSize = 1;
            button.BackColor = Color.FromArgb(48, 48, 48);
            button.ForeColor = Fg;
            button.Font = new Font("Microsoft YaHei UI", 9.5f);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
        }

        private void OnBrowse(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择 CrosshairWidget 的安装文件夹";
                dialog.ShowNewFolderButton = true;
                try { dialog.SelectedPath = InstallerCommon.NormalizeDir(_txtDir.Text); } catch { }
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _txtDir.Text = dialog.SelectedPath;
            }
        }

        private void OnInstall(object sender, EventArgs e)
        {
            if (_installing) return;
            string dir;
            try
            {
                dir = InstallerCommon.NormalizeDir(_txtDir.Text);
            }
            catch
            {
                MessageBox.Show(this, "安装位置不是有效的文件夹路径。", "CrosshairWidget 安装程序",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!InstallerCommon.IsSafeTarget(dir))
            {
                MessageBox.Show(this, "请选择一个专用的程序文件夹，不要使用磁盘根目录、Windows 目录或 Program Files 根目录。",
                    "CrosshairWidget 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!InstallerCommon.IsEmptyOrOurDirectory(dir))
            {
                MessageBox.Show(this, "该文件夹不为空，并且不是 CrosshairWidget 的安装目录：\r\n\r\n" + dir +
                    "\r\n\r\n请选择一个新的或空的专用文件夹。",
                    "CrosshairWidget 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string existing = InstallerCommon.GetInstalledDir();
            bool isUpdate = InstallerCommon.IsOurDirectory(dir) ||
                (!string.IsNullOrEmpty(existing) && InstallerCommon.SamePath(dir, existing));
            SetupOptions options = new SetupOptions();
            options.InstallDir = dir;
            options.IsUpdate = isUpdate;
            options.CreateDesktopShortcut = _chkDesktop.Checked;
            options.CreateStartMenuShortcut = _chkStartMenu.Checked;
            options.LaunchAfterInstall = _chkLaunch.Checked;
            BeginInstall(options);
        }

        private void BeginInstall(SetupOptions options)
        {
            _installing = true;
            SetInputsEnabled(false);
            _progress.Value = 0;
            _progress.Visible = true;
            _status.ForeColor = Accent;
            _status.Text = "正在准备安装…";
            _btnInstall.Text = "正在安装…";

            Thread worker = new Thread(delegate()
            {
                Exception failure = null;
                try
                {
                    SetupEngine.Install(options, delegate(int percent, string status)
                    {
                        PostProgress(percent, status);
                    });
                }
                catch (Exception ex)
                {
                    failure = ex;
                    InstallerCommon.WriteLog("Install failed: " + ex);
                }
                PostFinished(options, failure);
            });
            worker.IsBackground = true;
            worker.Name = "CrosshairWidget setup worker";
            worker.Start();
        }

        private void PostProgress(int percent, string status)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)delegate
                {
                    if (IsDisposed) return;
                    int value = Math.Max(0, Math.Min(100, percent));
                    _progress.Value = value;
                    _status.Text = status;
                });
            }
            catch { }
        }

        private void PostFinished(SetupOptions options, Exception failure)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)delegate { OnInstallFinished(options, failure); });
            }
            catch { }
        }

        private void OnInstallFinished(SetupOptions options, Exception failure)
        {
            _installing = false;
            if (failure != null)
            {
                _progress.Visible = false;
                _status.ForeColor = FgDim;
                _status.Text = "安装失败，请查看日志后重试。";
                _btnInstall.Text = "安装";
                SetInputsEnabled(true);
                MessageBox.Show(this,
                    "安装失败：\r\n" + failure.Message + "\r\n\r\n详细日志：" + InstallerCommon.LogPath,
                    "CrosshairWidget 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _progress.Value = 100;
            _status.Text = "安装完成";
            _status.ForeColor = Accent;
            _btnCancel.Enabled = false;
            _btnInstall.Text = "完成";
            _btnInstall.Enabled = false;
            SetInputsEnabled(false);
            _btnCancel.Enabled = false;

            string message = "CrosshairWidget " + InstallerCommon.Version + " 已安装到：\r\n" + options.InstallDir;
            if (options.CreateDesktopShortcut) message += "\r\n\r\n桌面快捷方式已就绪。";
            if (options.CreateStartMenuShortcut) message += "\r\n开始菜单快捷方式已就绪。";
            if (options.LaunchAfterInstall || _restartAfter)
                message += "\r\n\r\n点击「确定」后将启动 CrosshairWidget。";
            MessageBox.Show(this, message, "安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);

            try
            {
                if (options.LaunchAfterInstall || _restartAfter)
                    InstallerCommon.LaunchApp(options.InstallDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "安装已完成，但启动 CrosshairWidget 失败：\r\n" + ex.Message,
                    "CrosshairWidget 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Close();
        }

        private void SetInputsEnabled(bool enabled)
        {
            _txtDir.Enabled = enabled;
            _btnBrowse.Enabled = enabled;
            _chkDesktop.Enabled = enabled;
            _chkStartMenu.Enabled = enabled;
            _chkLaunch.Enabled = enabled;
            _btnInstall.Enabled = enabled;
            _btnCancel.Enabled = enabled;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_installing)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
