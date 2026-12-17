using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairWidget
{
    public class SettingsForm : Form
    {
        private readonly CrosshairSettings _cfg;
        private readonly OverlayForm _overlay;

        private Panel _preview;
        private Label _lblFile;
        private NumericUpDown _numSize, _numOpacity, _numX, _numY;
        private FlatSlider _sldSize, _sldOpacity, _sldX, _sldY;
        private CheckBox _chkVisible, _chkRight, _chkCapture, _chkSharp, _chkFullscreen;
        private Button _btnUpdate;
        private Label _lblVersion;
        private Bitmap _previewBitmap;
        private bool _syncing;
        private bool _checkingUpdates;

        // ── 配色 ──────────────────────────────────────────────────────
        private static readonly Color Bg = Color.FromArgb(30, 30, 30);
        private static readonly Color Bg2 = Color.FromArgb(22, 22, 22);
        private static readonly Color InputBg = Color.FromArgb(45, 45, 45);
        private static readonly Color Fg = Color.FromArgb(226, 226, 226);
        private static readonly Color FgDim = Color.FromArgb(140, 140, 140);
        private static readonly Color Accent = Color.FromArgb(76, 194, 255);
        private static readonly Color Line = Color.FromArgb(56, 56, 56);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public SettingsForm(CrosshairSettings cfg, OverlayForm overlay)
        {
            _cfg = cfg;
            _overlay = overlay;

            Text = AppInfo.DisplayName + " · 设置";
            ClientSize = new Size(920, 640);
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Microsoft YaHei UI", 9f);
            AllowDrop = true;
            DoubleBuffered = true;

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Left + 40, wa.Top + 60);

            BuildUi();
            WireEvents();
            SyncFromSettings();
            RefreshPreview();
            UpdateHotkeyWarn();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, 4);
            }
            catch
            {
            }
        }

        // ── 界面构建 ──────────────────────────────────────────────────

        private void BuildUi()
        {
            // 左：预览 + 说明
            Label previewTitle = MakeLabel("预览", 11f, FontStyle.Bold, Fg);
            previewTitle.Location = new Point(22, 18);
            previewTitle.AutoSize = true;
            Controls.Add(previewTitle);

            _preview = new Panel();
            _preview.Location = new Point(22, 46);
            _preview.Size = new Size(330, 230);
            _preview.BackColor = Bg2;
            _preview.Paint += PaintPreview;
            Controls.Add(_preview);

            Label notes = new Label();
            notes.AutoSize = false;
            notes.Location = new Point(22, 292);
            notes.Size = new Size(330, 300);
            notes.ForeColor = FgDim;
            notes.BackColor = Color.Transparent;
            notes.Font = new Font("Microsoft YaHei UI", 8.5f);
            notes.Text =
                "说明\r\n\r\n" +
                "· 准星是一个独立的透明置顶窗口，随程序常驻系统托盘。\r\n\r\n" +
                "· 游戏请使用「窗口化全屏 / 无边框」模式。独占全屏下系统不允许其他窗口覆盖画面，这是 Windows 的限制，不是 bug。\r\n\r\n" +
                "· 热键 Ctrl+Alt+X 随时开关准星；托盘图标可快速打开本面板。\r\n\r\n" +
                "· 选择 PNG 或把图片拖进本窗口，即可换成自己的准星。";
            Controls.Add(notes);

            // 右：图片
            Label picTitle = MakeLabel("准星图片", 11f, FontStyle.Bold, Fg);
            picTitle.Location = new Point(372, 18);
            picTitle.AutoSize = true;
            Controls.Add(picTitle);

            Button btnPick = MakeButton("选择 PNG…", 372, 46, 120, 38);
            btnPick.Click += OnPickImage;
            Controls.Add(btnPick);

            Button btnDesign = MakeButton("准星设计器…", 502, 46, 130, 38);
            btnDesign.Click += OnOpenDesigner;
            Controls.Add(btnDesign);

            _lblFile = MakeLabel("当前：内置默认十字", 8.5f, FontStyle.Regular, FgDim);
            _lblFile.Location = new Point(372, 92);
            _lblFile.Size = new Size(500, 22);
            Controls.Add(_lblFile);

            Panel divider = new Panel();
            divider.Location = new Point(372, 126);
            divider.Size = new Size(500, 1);
            divider.BackColor = Line;
            Controls.Add(divider);

            // 参数行
            BuildRow("尺寸", 142, 8, 512, delegate (int v) { _cfg.TargetSize = v; _overlay.Rebuild(); RefreshPreview(); },
                out _numSize, out _sldSize);

            BuildRow("透明度", 186, 0, 100, delegate (int v) { _cfg.Opacity = v; _overlay.Rebuild(); RefreshPreview(); },
                out _numOpacity, out _sldOpacity);

            BuildRow("水平偏移 X", 230, -1000, 1000, delegate (int v) { _cfg.OffsetX = v; _overlay.Reposition(); RefreshPreview(); },
                out _numX, out _sldX);

            BuildRow("垂直偏移 Y", 274, -1000, 1000, delegate (int v) { _cfg.OffsetY = v; _overlay.Reposition(); RefreshPreview(); },
                out _numY, out _sldY);

            Button btnCenter = MakeButton("一键居中", 372, 320, 140, 36);
            btnCenter.Click += delegate
            {
                _syncing = true;
                _numX.Value = 0;
                _numY.Value = 0;
                _sldX.SetValueSilently(0);
                _sldY.SetValueSilently(0);
                _syncing = false;
                _cfg.OffsetX = 0;
                _cfg.OffsetY = 0;
                _overlay.Reposition();
                RefreshPreview();
            };
            Controls.Add(btnCenter);

            // 开关
            _chkVisible = MakeCheck("显示准星（Ctrl+Alt+X 切换）", 372, 374);
            _chkVisible.CheckedChanged += delegate
            {
                if (_syncing) return;
                _cfg.Visible = _chkVisible.Checked;
                _overlay.SetUserVisible(_cfg.Visible);
            };
            Controls.Add(_chkVisible);

            _chkRight = MakeCheck("按住鼠标右键时隐藏（开镜时不挡视野）", 372, 404);
            _chkRight.CheckedChanged += delegate
            {
                if (_syncing) return;
                _cfg.HideOnRightClick = _chkRight.Checked;
                _overlay.UpdateFeatureTimers();
            };
            Controls.Add(_chkRight);

            _chkCapture = MakeCheck("截图 / 录屏中隐藏准星", 372, 434);
            _chkCapture.CheckedChanged += delegate
            {
                if (_syncing) return;
                _cfg.HideInCapture = _chkCapture.Checked;
                _overlay.ApplyCaptureAffinity();
            };
            Controls.Add(_chkCapture);

            _chkSharp = MakeCheck("像素风锐利缩放（放大小图时保持硬边）", 372, 464);
            _chkSharp.CheckedChanged += delegate
            {
                if (_syncing) return;
                _cfg.PixelSharp = _chkSharp.Checked;
                _overlay.Rebuild();
                RefreshPreview();
            };
            Controls.Add(_chkSharp);

            _chkFullscreen = MakeCheck("仅当窗口铺满屏幕时显示", 372, 494);
            _chkFullscreen.CheckedChanged += delegate
            {
                if (_syncing) return;
                _cfg.OnlyWhenFullscreen = _chkFullscreen.Checked;
                _overlay.UpdateFeatureTimers();
            };
            Controls.Add(_chkFullscreen);

            // 底部
            Label hotkey = MakeLabel("热键：Ctrl+Alt+X", 8.5f, FontStyle.Regular, Accent);
            hotkey.Location = new Point(372, 536);
            hotkey.AutoSize = true;
            Controls.Add(hotkey);

            Button btnFolder = MakeButton("打开配置目录", 372, 566, 130, 32);
            btnFolder.Click += delegate
            {
                try
                {
                    if (!Directory.Exists(CrosshairSettings.AppDir))
                        Directory.CreateDirectory(CrosshairSettings.AppDir);
                    Process.Start("explorer.exe", CrosshairSettings.AppDir);
                }
                catch
                {
                }
            };
            Controls.Add(btnFolder);

            _btnUpdate = MakeButton("检查更新…", 512, 566, 130, 32);
            _btnUpdate.Click += delegate { CheckForUpdates(); };
            Controls.Add(_btnUpdate);

            _lblVersion = MakeLabel("v" + AppInfo.Version, 8.5f, FontStyle.Regular, FgDim);
            _lblVersion.Location = new Point(648, 566);
            _lblVersion.Size = new Size(86, 32);
            _lblVersion.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(_lblVersion);

            Button btnClose = MakeButton("关闭", 742, 566, 130, 32);
            btnClose.Click += delegate { Hide(); };
            Controls.Add(btnClose);
        }

        private Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", size, style);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoSize = false;
            return l;
        }

        private Button MakeButton(string text, int x, int y, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(72, 72, 72);
            b.FlatAppearance.BorderSize = 1;
            b.BackColor = Color.FromArgb(48, 48, 48);
            b.ForeColor = Fg;
            b.Font = new Font("Microsoft YaHei UI", 9f);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private CheckBox MakeCheck(string text, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Location = new Point(x, y);
            c.AutoSize = true;
            c.ForeColor = Fg;
            c.BackColor = Color.Transparent;
            c.Font = new Font("Microsoft YaHei UI", 9f);
            c.Cursor = Cursors.Hand;
            c.UseVisualStyleBackColor = false;
            return c;
        }

        private void BuildRow(string caption, int y, int min, int max,
            Action<int> apply, out NumericUpDown num, out FlatSlider slider)
        {
            Label lbl = MakeLabel(caption, 9f, FontStyle.Regular, FgDim);
            lbl.Location = new Point(372, y + 4);
            lbl.Size = new Size(86, 22);
            Controls.Add(lbl);

            num = new NumericUpDown();
            num.Location = new Point(462, y);
            num.Size = new Size(82, 26);
            num.Minimum = min;
            num.Maximum = max;
            num.BackColor = InputBg;
            num.ForeColor = Fg;
            num.BorderStyle = BorderStyle.FixedSingle;
            num.Font = new Font("Microsoft YaHei UI", 9f);
            Controls.Add(num);

            slider = new FlatSlider();
            slider.Location = new Point(556, y + 1);
            slider.Size = new Size(318, 24);
            slider.BackColor = Bg;
            slider.Minimum = min;
            slider.Maximum = max;
            Controls.Add(slider);

            NumericUpDown capturedNum = num;
            FlatSlider capturedSlider = slider;

            capturedNum.ValueChanged += delegate
            {
                if (_syncing) return;
                _syncing = true;
                capturedSlider.SetValueSilently((int)capturedNum.Value);
                _syncing = false;
                apply((int)capturedNum.Value);
            };

            capturedSlider.ValueChanged += delegate
            {
                if (_syncing) return;
                _syncing = true;
                capturedNum.Value = capturedSlider.Value;
                _syncing = false;
                apply(capturedSlider.Value);
            };
        }

        // ── 事件 ──────────────────────────────────────────────────────

        private void WireEvents()
        {
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                e.Cancel = true;
                _cfg.Save();
                Hide();
            };
        }

        private void OnPickImage(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择准星图片";
                dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    ApplyImage(dlg.FileName);
                }
            }
        }

        private void OnOpenDesigner(object sender, EventArgs e)
        {
            using (CrosshairDesignerForm dlg = new CrosshairDesignerForm(_cfg, _overlay, OnDesignerChanged))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OnDesignerChanged()
        {
            _lblFile.Text = "当前：" + _cfg.SourceDisplayName();
            _lblFile.ForeColor = Accent;
            RefreshPreview();
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0 && IsImageFile(files[0]))
                {
                    e.Effect = DragDropEffects.Copy;
                    return;
                }
            }
            e.Effect = DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null && files.Length > 0 && IsImageFile(files[0]))
            {
                ApplyImage(files[0]);
            }
        }

        private static bool IsImageFile(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg"
                || ext == ".bmp" || ext == ".gif";
        }

        private void ApplyImage(string path)
        {
            try
            {
                _cfg.ImportImage(path);
                _cfg.Source = CrosshairSource.Image;
                _overlay.ReloadImage();
                _lblFile.Text = "当前：" + Path.GetFileName(path);
                _lblFile.ForeColor = Accent;
                RefreshPreview();
                _cfg.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "图片导入失败：\r\n" + ex.Message, "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ── 同步 ──────────────────────────────────────────────────────

        private void SyncFromSettings()
        {
            _syncing = true;
            _numSize.Value = _cfg.TargetSize;
            _numOpacity.Value = _cfg.Opacity;
            _numX.Value = _cfg.OffsetX;
            _numY.Value = _cfg.OffsetY;
            _sldSize.SetValueSilently(_cfg.TargetSize);
            _sldOpacity.SetValueSilently(_cfg.Opacity);
            _sldX.SetValueSilently(_cfg.OffsetX);
            _sldY.SetValueSilently(_cfg.OffsetY);
            _chkVisible.Checked = _cfg.Visible;
            _chkRight.Checked = _cfg.HideOnRightClick;
            _chkCapture.Checked = _cfg.HideInCapture;
            _chkSharp.Checked = _cfg.PixelSharp;
            _chkFullscreen.Checked = _cfg.OnlyWhenFullscreen;
            _syncing = false;

            _lblFile.Text = "当前：" + _cfg.SourceDisplayName();
            _lblFile.ForeColor = (_cfg.Source == CrosshairSource.Generated || _cfg.HasCustomImage)
                ? Accent : FgDim;
        }

        /// <summary>托盘菜单改了状态后，把界面同步回来。</summary>
        public void ReloadFromSettings()
        {
            SyncFromSettings();
            RefreshPreview();
        }

        private void UpdateHotkeyWarn()
        {
            if (_overlay.HotkeyOk) return;
            Label l = MakeLabel("热键 Ctrl+Alt+X 已被其他程序占用，请用托盘菜单开关",
                8f, FontStyle.Regular, Color.FromArgb(230, 160, 80));
            l.Name = "hotkeyWarn";
            l.Location = new Point(500, 534);
            l.Size = new Size(372, 22);
            l.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(l);
        }

        // ── 手动检查更新 ──────────────────────────────────────────────

        /// <summary>设置面板按钮和托盘菜单共用入口。联网只发生在用户明确点击之后。</summary>
        public void CheckForUpdates()
        {
            if (_checkingUpdates || IsDisposed) return;
            _checkingUpdates = true;
            _btnUpdate.Enabled = false;
            _btnUpdate.Text = "正在检查…";

            ThreadPool.QueueUserWorkItem(delegate
            {
                ReleaseInfo info = null;
                string error = null;
                try
                {
                    info = UpdateChecker.FetchLatest();
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                RunOnUi(delegate { OnUpdateChecked(info, error); });
            });
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)delegate
                {
                    if (!IsDisposed) action();
                });
            }
            catch
            {
            }
        }

        private void ResetUpdateButton()
        {
            _checkingUpdates = false;
            _btnUpdate.Enabled = true;
            _btnUpdate.Text = "检查更新…";
        }

        private void OnUpdateChecked(ReleaseInfo info, string error)
        {
            if (error != null)
            {
                ResetUpdateButton();
                MessageBox.Show(this, error, "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (info == null)
            {
                ResetUpdateButton();
                MessageBox.Show(this,
                    "还没有发布可下载的新版本。\r\n当前版本：" + AppInfo.Version,
                    "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!UpdateChecker.IsNewer(info.Version, AppInfo.Version))
            {
                ResetUpdateButton();
                MessageBox.Show(this,
                    "当前已是最新版本（" + AppInfo.Version + "）。",
                    "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult answer = MessageBox.Show(this,
                "发现新版本 " + info.Version + "（当前 " + AppInfo.Version + "）。\r\n\r\n" +
                "是否现在下载并安装？\r\n" +
                "安装程序会请求管理员权限，然后自动关闭、替换并重新启动 CrosshairWidget。\r\n" +
                "你的准星参数和自定义图片会保留。",
                "发现新版本", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
            {
                ResetUpdateButton();
                return;
            }
            StartUpdateDownload(info);
        }

        private void StartUpdateDownload(ReleaseInfo info)
        {
            _btnUpdate.Enabled = false;
            _btnUpdate.Text = "正在下载 0%";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null;
                string error = null;
                try
                {
                    path = UpdateChecker.DownloadInstaller(info, delegate(int percent)
                    {
                        RunOnUi(delegate
                        {
                            _btnUpdate.Text = percent >= 100 ? "下载完成" : "正在下载 " + percent + "%";
                        });
                    });
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                RunOnUi(delegate { OnUpdateDownloaded(path, error); });
            });
        }

        private void OnUpdateDownloaded(string path, string error)
        {
            if (error != null || string.IsNullOrEmpty(path))
            {
                ResetUpdateButton();
                MessageBox.Show(this, error ?? "下载安装程序失败，请稍后重试。",
                    "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(path, "/quiet /restart");
                psi.UseShellExecute = true;
                Process.Start(psi);
                _btnUpdate.Text = "正在安装…";
                // 保持按钮禁用；安装程序会发送退出信号，本实例保存配置后自行退出。
            }
            catch (Win32Exception ex)
            {
                ResetUpdateButton();
                string message = ex.NativeErrorCode == 1223
                    ? "已取消管理员授权，未开始安装。\r\nCrosshairWidget 仍在运行，你可以稍后重试。"
                    : "无法启动安装程序：\r\n" + ex.Message;
                MessageBox.Show(this, message, "检查更新", MessageBoxButtons.OK,
                    ex.NativeErrorCode == 1223 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                ResetUpdateButton();
                MessageBox.Show(this, "无法启动安装程序：\r\n" + ex.Message,
                    "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void RefreshPreview()
        {
            if (_previewBitmap != null)
            {
                _previewBitmap.Dispose();
                _previewBitmap = null;
            }
            _previewBitmap = _cfg.LoadCrosshairBitmap();
            if (_preview != null) _preview.Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ReloadFromSettings();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _previewBitmap != null)
            {
                _previewBitmap.Dispose();
                _previewBitmap = null;
            }
            base.Dispose(disposing);
        }

        // ── 预览绘制 ──────────────────────────────────────────────────

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Bg2);

            Rectangle area = new Rectangle(0, 0, _preview.Width, _preview.Height);
            Rectangle inner = Rectangle.Inflate(area, -14, -14);
            if (inner.Width < 20 || inner.Height < 20) return;

            int sw = inner.Width;
            int sh = (int)Math.Round(sw * 9.0 / 16.0);
            if (sh > inner.Height)
            {
                sh = inner.Height;
                sw = (int)Math.Round(sh * 16.0 / 9.0);
            }

            Rectangle box = new Rectangle(
                inner.X + (inner.Width - sw) / 2,
                inner.Y + (inner.Height - sh) / 2,
                sw, sh);

            using (SolidBrush b = new SolidBrush(Color.FromArgb(36, 36, 36)))
                g.FillRectangle(b, box);
            using (Pen p = new Pen(Color.FromArgb(76, 76, 76)))
                g.DrawRectangle(p, box);

            int midX = box.X + box.Width / 2;
            int midY = box.Y + box.Height / 2;

            using (Pen p = new Pen(Color.FromArgb(54, 54, 54)))
            {
                p.DashStyle = DashStyle.Dash;
                g.DrawLine(p, midX, box.Y + 4, midX, box.Bottom - 4);
                g.DrawLine(p, box.X + 4, midY, box.Right - 4, midY);
            }

            Rectangle real = Screen.PrimaryScreen.Bounds;
            double k = (double)box.Width / Math.Max(1, real.Width);

            // 按位图的真实像素宽高折算预览大小；生成器模式下位图尺寸就是最终像素尺寸。
            int realW = (_previewBitmap != null && _previewBitmap.Width > 0)
                ? _previewBitmap.Width
                : _cfg.TargetSize;
            int cw = (int)Math.Round(realW * k);
            if (cw < 6) cw = 6;

            int cx = midX + (int)Math.Round(_cfg.OffsetX * k);
            int cy = midY + (int)Math.Round(_cfg.OffsetY * k);

            int ch = cw;
            if (_previewBitmap != null)
            {
                double ar = (double)_previewBitmap.Height / Math.Max(1, _previewBitmap.Width);
                ch = Math.Max(4, (int)Math.Round(cw * ar));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_previewBitmap,
                    new Rectangle(cx - cw / 2, cy - ch / 2, cw, ch));
            }
            else
            {
                using (Pen p = new Pen(Accent, 2f))
                {
                    g.DrawLine(p, cx, cy - 4, cx, cy + 4);
                    g.DrawLine(p, cx - 4, cy, cx + 4, cy);
                }
            }
        }
    }
}
