using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;

namespace CrosshairWidget
{
    /// <summary>
    /// 全屏透明置顶准星窗口。
    ///
    /// 关键设计：
    ///   1) 扩展样式 = LAYERED | TRANSPARENT | TOPMOST | NOACTIVATE | TOOLWINDOW
    ///      → 逐像素透明、鼠标完全穿透、永不抢焦点、不占 Alt+Tab
    ///   2) 用 UpdateLayeredWindow 直接贴一张 32bppPArgb 位图
    ///      → PNG 的半透明边缘能正确混合，不会出现黑边
    ///   3) 窗口尺寸只有准星本身那么大，不铺满全屏
    ///      → CPU / 内存开销接近 0，也不会拦截任何区域
    ///
    /// 本类不注入任何进程、不读游戏内存、不 hook DirectX —— 只是一个普通桌面窗口。
    /// </summary>
    public class OverlayForm : Form
    {
        private readonly CrosshairSettings _cfg;
        private readonly Timer _poll;
        private readonly Timer _screenCheck;

        private Bitmap _source;        // 原始准星图（未缩放）
        private Bitmap _rendered;      // 已缩放到目标尺寸的帧

        // UpdateLayeredWindow 用的 GDI 资源。只在位图变化时重建，移动时复用。
        private IntPtr _memDc = IntPtr.Zero;
        private IntPtr _hBitmap = IntPtr.Zero;
        private IntPtr _oldBitmap = IntPtr.Zero;

        private readonly StringBuilder _className = new StringBuilder(64);

        private bool _rightDown;
        private bool _userVisible = true;
        private bool _fullscreenBlocked;
        private bool _hotkeyOk;

        private const int HOTKEY_TOGGLE = 0xA511;

        /// <summary>准星显示状态发生变化（热键、设置面板或托盘菜单）时触发。</summary>
        public event EventHandler UserVisibleChanged;

        public OverlayForm(CrosshairSettings cfg)
        {
            _cfg = cfg;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Black;
            Size = new Size(1, 1);
            Location = new Point(-32000, -32000);
            MinimizeBox = false;
            MaximizeBox = false;
            Text = "CrosshairWidget Overlay";

            SetStyle(ControlStyles.Opaque, true);
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);

            _poll = new Timer();
            _poll.Interval = 16;
            _poll.Tick += OnPollTick;

            _screenCheck = new Timer();
            _screenCheck.Interval = 400;
            _screenCheck.Tick += OnScreenCheckTick;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED
                            | Native.WS_EX_TRANSPARENT
                            | Native.WS_EX_TOPMOST
                            | Native.WS_EX_NOACTIVATE
                            | Native.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        // 完全由 UpdateLayeredWindow 提供像素，WinForms 的绘制一律禁掉
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        public bool HotkeyOk
        {
            get { return _hotkeyOk; }
        }

        // ── 生命周期 ──────────────────────────────────────────────────

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // WinForms 在 Show() 时会按 ShowInTaskbar / TopMost 重算一次 ExStyle，
            // 有可能把我们加的位冲掉，所以这里再强制并回去，确保 LAYERED 一定在。
            int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
            ex |= Native.WS_EX_LAYERED
                | Native.WS_EX_TRANSPARENT
                | Native.WS_EX_TOPMOST
                | Native.WS_EX_NOACTIVATE
                | Native.WS_EX_TOOLWINDOW;
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);

            _hotkeyOk = Native.RegisterHotKey(Handle, HOTKEY_TOGGLE,
                Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 0x58 /* X */);
            ApplyCaptureAffinity();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, HOTKEY_TOGGLE);
            base.OnHandleDestroyed(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateFeatureTimers();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_poll != null) { _poll.Stop(); _poll.Dispose(); }
                if (_screenCheck != null) { _screenCheck.Stop(); _screenCheck.Dispose(); }
                ReleaseLayeredResources();
                if (_rendered != null) { _rendered.Dispose(); _rendered = null; }
                if (_source != null) { _source.Dispose(); _source = null; }
            }
            base.Dispose(disposing);
        }

        // ── 对外接口 ──────────────────────────────────────────────────

        /// <summary>重新读取准星图片并整帧重建（换了图或改了尺寸/透明度时调用）。</summary>
        public void ReloadImage()
        {
            Bitmap fresh = _cfg.LoadCrosshairBitmap();
            if (_source != null) _source.Dispose();
            _source = fresh;
            Rebuild();
        }

        /// <summary>只用新参数重绘当前图（改尺寸/透明度时调用）。</summary>
        public void Rebuild()
        {
            if (_source == null)
            {
                _source = _cfg.LoadCrosshairBitmap();
            }
            if (_source == null) return;

            bool generated = _cfg.Source == CrosshairSource.Generated;

            int w, h;
            if (generated)
            {
                // 生成器返回的位图已经是最终像素尺寸，不能再按 TargetSize 缩放；
                // 否则会产生二次插值，边缘变糊，尺寸也会随参数变化而跳动。
                w = Math.Max(1, _source.Width);
                h = Math.Max(1, _source.Height);
            }
            else
            {
                double scale = (double)_cfg.TargetSize / Math.Max(_source.Width, _source.Height);
                w = Math.Max(1, (int)Math.Round(_source.Width * scale));
                h = Math.Max(1, (int)Math.Round(_source.Height * scale));
            }

            Bitmap frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(frame))
            {
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;

                // 同尺寸搬运时插值模式无关紧要，统一用最近邻避免任何重采样
                bool noResample = generated || (w == _source.Width && h == _source.Height);
                if (noResample || _cfg.PixelSharp)
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                }
                else
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                }

                float alpha = (float)(_cfg.Opacity / 100.0);
                if (alpha < 0f) alpha = 0f;
                if (alpha > 1f) alpha = 1f;

                ColorMatrix cm = new ColorMatrix();
                cm.Matrix00 = 1f;
                cm.Matrix11 = 1f;
                cm.Matrix22 = 1f;
                cm.Matrix33 = alpha;
                cm.Matrix44 = 1f;

                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                    g.DrawImage(_source, new Rectangle(0, 0, w, h),
                        0, 0, _source.Width, _source.Height, GraphicsUnit.Pixel, ia);
                }
            }

            ReleaseLayeredResources();
            if (_rendered != null) _rendered.Dispose();
            _rendered = frame;

            Reposition();
        }

        /// <summary>
        /// 只在对应功能开启时运行轮询定时器。默认状态下两个定时器都停止，
        /// 常驻托盘时不会以 60Hz / 2.5Hz 的频率白白唤醒 UI 线程。
        /// 修改「按住右键隐藏」或「仅全屏时显示」后需要调用本方法。
        /// </summary>
        public void UpdateFeatureTimers()
        {
            if (_cfg.HideOnRightClick)
            {
                if (!_poll.Enabled) _poll.Start();
            }
            else
            {
                if (_poll.Enabled) _poll.Stop();
                if (_rightDown)
                {
                    _rightDown = false;
                    RefreshVisibility();
                }
            }

            if (_cfg.OnlyWhenFullscreen)
            {
                if (!_screenCheck.Enabled) _screenCheck.Start();
                EvaluateFullscreen();
            }
            else
            {
                if (_screenCheck.Enabled) _screenCheck.Stop();
                if (_fullscreenBlocked)
                {
                    _fullscreenBlocked = false;
                    RefreshVisibility();
                }
            }
        }

        /// <summary>只挪位置，不重算像素（拖 X/Y 滑块时调用，省一半开销）。</summary>
        public void Reposition()
        {
            if (_rendered == null) return;
            if (!IsHandleCreated) return;

            Rectangle b = Screen.PrimaryScreen.Bounds;
            // 用「屏幕中心 - 位图半宽」而不是「(屏幕宽 - 位图宽)/2」：
            // 后者对奇数宽度是向下取整，会让位图整体偏左半个像素。
            // 位图内部几何中心在 side/2（画布取奇数边长），这样才对得上屏幕正中。
            int x = b.Left + b.Width / 2 - _rendered.Width / 2 + _cfg.OffsetX;
            int y = b.Top + b.Height / 2 - _rendered.Height / 2 + _cfg.OffsetY;
            Blit(x, y);
        }

        public void SetUserVisible(bool visible)
        {
            bool changed = _userVisible != visible;
            _userVisible = visible;
            _cfg.Visible = visible;
            RefreshVisibility();
            if (changed)
            {
                EventHandler handler = UserVisibleChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public bool UserVisible
        {
            get { return _userVisible; }
        }

        /// <summary>切换「截图/录屏中隐藏」。必须在 handle 创建之后调用。</summary>
        public void ApplyCaptureAffinity()
        {
            if (!IsHandleCreated) return;
            uint affinity = _cfg.HideInCapture ? Native.WDA_EXCLUDEFROMCAPTURE : Native.WDA_NONE;
            try
            {
                Native.SetWindowDisplayAffinity(Handle, affinity);
            }
            catch
            {
                // Win10 2004 之前不支持 WDA_EXCLUDEFROMCAPTURE，忽略
            }
        }

        public void ToggleVisible()
        {
            SetUserVisible(!_userVisible);
            _cfg.Save();
        }

        // ── 渲染 ──────────────────────────────────────────────────────

        private void Blit(int x, int y)
        {
            if (_rendered == null || !IsHandleCreated) return;

            EnsureLayeredResources();
            if (_memDc == IntPtr.Zero) return;

            IntPtr screenDc = IntPtr.Zero;

            try
            {
                screenDc = Native.GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero) return;

                Native.SIZE size = new Native.SIZE(_rendered.Width, _rendered.Height);
                Native.POINT srcPt = new Native.POINT(0, 0);
                Native.POINT dstPt = new Native.POINT(x, y);

                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = Native.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = Native.AC_SRC_ALPHA;

                Native.UpdateLayeredWindow(Handle, screenDc, ref dstPt, ref size,
                    _memDc, ref srcPt, 0, ref blend, Native.ULW_ALPHA);
            }
            catch
            {
            }
            finally
            {
                if (screenDc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        /// <summary>为当前 _rendered 位图建立并缓存 GDI 内存 DC 与 HBITMAP。</summary>
        private void EnsureLayeredResources()
        {
            if (_memDc != IntPtr.Zero || _rendered == null) return;

            IntPtr screenDc = IntPtr.Zero;
            IntPtr memDc = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;

            try
            {
                screenDc = Native.GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero) return;

                memDc = Native.CreateCompatibleDC(screenDc);
                if (memDc == IntPtr.Zero) return;

                // 传 Color.FromArgb(0) 才会生成带 alpha 通道的 DIB
                hBitmap = _rendered.GetHbitmap(Color.FromArgb(0));
                if (hBitmap == IntPtr.Zero) return;

                IntPtr old = Native.SelectObject(memDc, hBitmap);
                if (old == IntPtr.Zero) return;

                _memDc = memDc;
                _hBitmap = hBitmap;
                _oldBitmap = old;
                memDc = IntPtr.Zero;
                hBitmap = IntPtr.Zero;
            }
            finally
            {
                if (memDc != IntPtr.Zero) Native.DeleteDC(memDc);
                if (hBitmap != IntPtr.Zero) Native.DeleteObject(hBitmap);
                if (screenDc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void ReleaseLayeredResources()
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero) Native.SelectObject(_memDc, _oldBitmap);
                Native.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            if (_hBitmap != IntPtr.Zero)
            {
                Native.DeleteObject(_hBitmap);
                _hBitmap = IntPtr.Zero;
            }
            _oldBitmap = IntPtr.Zero;
        }

        // ── 可见性 ────────────────────────────────────────────────────

        private void RefreshVisibility()
        {
            bool shouldShow = _userVisible && !_rightDown && !_fullscreenBlocked;

            if (shouldShow)
            {
                if (!Visible) Show();
                Reposition();
            }
            else
            {
                if (Visible) Hide();
            }
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            bool down = false;
            if (_cfg.HideOnRightClick)
            {
                // 全局键状态，不需要 hook，也不需要窗口有焦点
                short state = Native.GetAsyncKeyState(Native.VK_RBUTTON);
                down = (state & 0x8000) != 0;
            }

            if (down != _rightDown)
            {
                _rightDown = down;
                RefreshVisibility();
            }
        }

        private void OnScreenCheckTick(object sender, EventArgs e)
        {
            EvaluateFullscreen();
        }

        private void EvaluateFullscreen()
        {
            bool blocked = _cfg.OnlyWhenFullscreen && !IsForegroundFullscreen();
            if (blocked != _fullscreenBlocked)
            {
                _fullscreenBlocked = blocked;
                RefreshVisibility();
            }
        }

        /// <summary>
        /// 判断前台窗口是不是铺满整块屏幕。
        /// 开启「仅当窗口铺满屏幕时显示」后，用它决定是否显示准星。
        /// </summary>
        private bool IsForegroundFullscreen()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (fg == Handle) return false;
            if (fg == Native.GetDesktopWindow()) return false;

            _className.Clear();
            Native.GetClassName(fg, _className, _className.Capacity);
            string cls = _className.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Button")
                return false;

            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;

            Rectangle b = Screen.FromHandle(fg).Bounds;
            return r.Left <= b.Left && r.Top <= b.Top
                && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        // ── 消息 ──────────────────────────────────────────────────────

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_TOGGLE)
            {
                ToggleVisible();
                return;
            }
            base.WndProc(ref m);
        }
    }
}
