using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairWidget
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool showSettingsOnStart = true;
            bool showRequested = false;
            for (int i = 0; args != null && i < args.Length; i++)
            {
                string arg = (args[i] ?? "").Trim().ToLowerInvariant();
                if (arg == "--exit" || arg == "/exit")
                {
                    // 安装/卸载程序用它让正在运行的实例先保存配置再退出。
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        if (AppControl.SignalExit()) return;
                        Thread.Sleep(50);
                    }
                    return;
                }
                if (arg == "--show" || arg == "/show")
                {
                    showRequested = true;
                }
                else if (arg == "--tray" || arg == "/tray")
                {
                    showSettingsOnStart = false;
                }
            }

            if (showRequested && AppControl.SignalShow()) return;
            if (showRequested) showSettingsOnStart = true;

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "CrosshairWidget.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // 再次双击桌面/开始菜单图标时，不弹“已经在运行”，而是打开现有实例的设置面板。
                    for (int attempt = 0; attempt < 25; attempt++)
                    {
                        if (AppControl.SignalShow()) return;
                        Thread.Sleep(100);
                    }
                    MessageBox.Show("CrosshairWidget 已经在运行，请查看右下角系统托盘中的准星图标。",
                        AppInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                // 必须在创建任何窗口之前声明 DPI 感知，否则高缩放比下坐标会偏
                try
                {
                    Native.SetProcessDPIAware();
                }
                catch
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                Application.Run(new TrayContext(showSettingsOnStart));
            }
        }
    }

    /// <summary>托盘常驻 + 覆盖层 + 设置面板的生命周期管理。</summary>
    internal class TrayContext : ApplicationContext
    {
        private readonly CrosshairSettings _cfg;
        private readonly OverlayForm _overlay;
        private readonly SettingsForm _settings;
        private readonly NotifyIcon _tray;
        private readonly Control _dispatcher;
        private readonly AppControlListener _listener;
        private bool _exiting;

        public TrayContext(bool showSettingsOnStart)
        {
            _cfg = CrosshairSettings.Load();

            _overlay = new OverlayForm(_cfg);
            _overlay.Show();                 // 建出 handle
            _overlay.ReloadImage();          // 首次渲染
            _overlay.SetUserVisible(_cfg.Visible);
            _overlay.ApplyCaptureAffinity();

            _settings = new SettingsForm(_cfg, _overlay);
            _overlay.UserVisibleChanged += delegate { _settings.ReloadFromSettings(); };
            _overlay.UpdateFeatureTimers();

            _tray = new NotifyIcon();
            _tray.Icon = BuildTrayIcon();
            _tray.Text = AppInfo.DisplayName;
            _tray.Visible = true;
            _tray.ContextMenuStrip = BuildMenu();
            _tray.DoubleClick += delegate { ShowSettings(); };

            // 隐藏的调度控件只用于把控制线程的信号安全地切回 WinForms 界面线程。
            _dispatcher = new Control();
            _dispatcher.CreateControl();
            _listener = new AppControlListener();
            _listener.Start(
                delegate { Dispatch(ShowSettings); },
                delegate { Dispatch(ExitApp); });

            if (showSettingsOnStart)
                Dispatch(ShowSettings);
        }

        private void Dispatch(Action action)
        {
            if (_exiting || action == null) return;
            try
            {
                if (_dispatcher != null && _dispatcher.IsHandleCreated && !_dispatcher.IsDisposed)
                {
                    _dispatcher.BeginInvoke((Action)delegate
                    {
                        if (!_exiting) action();
                    });
                }
            }
            catch
            {
            }
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(38, 38, 38);
            menu.ForeColor = Color.FromArgb(226, 226, 226);
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
            menu.ShowImageMargin = false;
            menu.Font = new Font("Microsoft YaHei UI", 9f);

            ToolStripMenuItem miSettings = new ToolStripMenuItem("打开设置…");
            miSettings.Click += delegate { ShowSettings(); };

            ToolStripMenuItem miUpdate = new ToolStripMenuItem("检查更新…");
            miUpdate.Click += delegate
            {
                ShowSettings();
                _settings.CheckForUpdates();
            };

            ToolStripMenuItem mv = new ToolStripMenuItem("显示准星");
            mv.Click += delegate
            {
                _overlay.SetUserVisible(!_cfg.Visible);
                _cfg.Save();
            };

            ToolStripMenuItem mc = new ToolStripMenuItem("截图 / 录屏中隐藏");
            mc.Click += delegate
            {
                _cfg.HideInCapture = !_cfg.HideInCapture;
                _overlay.ApplyCaptureAffinity();
                _cfg.Save();
                _settings.ReloadFromSettings();
            };

            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += delegate { ExitApp(); };

            menu.Items.Add(miSettings);
            menu.Items.Add(miUpdate);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(mv);
            menu.Items.Add(mc);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);

            menu.Opening += delegate
            {
                mv.Checked = _cfg.Visible;
                mc.Checked = _cfg.HideInCapture;
            };

            return menu;
        }

        private void ShowSettings()
        {
            _settings.ReloadFromSettings();
            _settings.Show();
            if (_settings.WindowState == FormWindowState.Minimized)
                _settings.WindowState = FormWindowState.Normal;
            _settings.Activate();
            _settings.BringToFront();
        }

        private void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;
            _cfg.Save();
            _tray.Visible = false;
            _tray.Dispose();
            _settings.Dispose();
            _overlay.Dispose();
            try { _listener.Dispose(); } catch { }
            try { _dispatcher.Dispose(); } catch { }
            ExitThread();
        }

        private static Icon BuildTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    int c = 16, gap = 3, arm = 8;
                    using (Pen outline = new Pen(Color.FromArgb(210, 0, 0, 0), 5f))
                    using (Pen fill = new Pen(Color.FromArgb(255, 96, 210, 255), 3f))
                    {
                        outline.StartCap = LineCap.Round;
                        outline.EndCap = LineCap.Round;
                        fill.StartCap = LineCap.Round;
                        fill.EndCap = LineCap.Round;

                        Point[] lines = new Point[]
                        {
                            new Point(c, c - gap - arm), new Point(c, c - gap),
                            new Point(c, c + gap),       new Point(c, c + gap + arm),
                            new Point(c - gap - arm, c), new Point(c - gap, c),
                            new Point(c + gap, c),       new Point(c + gap + arm, c)
                        };

                        for (int i = 0; i < lines.Length; i += 2)
                            g.DrawLine(outline, lines[i], lines[i + 1]);
                        for (int i = 0; i < lines.Length; i += 2)
                            g.DrawLine(fill, lines[i], lines[i + 1]);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon ic = (Icon)Icon.FromHandle(hIcon).Clone();
                Native.DestroyIcon(hIcon);
                return ic;
            }
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Color.FromArgb(58, 58, 58); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(76, 194, 255); } }
        public override Color MenuBorder { get { return Color.FromArgb(70, 70, 70); } }
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(38, 38, 38); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(38, 38, 38); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(38, 38, 38); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(38, 38, 38); } }
        public override Color SeparatorDark { get { return Color.FromArgb(64, 64, 64); } }
        public override Color SeparatorLight { get { return Color.FromArgb(64, 64, 64); } }
    }
}
