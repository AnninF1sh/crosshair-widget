using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CrosshairWidget
{
    /// <summary>
    /// 准星设计器：参数化生成准星，参数参照 CS2 / Valorant 的体系。
    /// 所有改动实时生效，关闭即保存。
    /// </summary>
    public class CrosshairDesignerForm : Form
    {
        private readonly CrosshairSettings _cfg;
        private readonly OverlayForm _overlay;
        private readonly Action _onChanged;

        private Panel _preview;
        private ComboBox _cmbPreset;
        private NumericUpDown _numLength, _numThickness, _numGap, _numAngle, _numArms;
        private FlatSlider _sldLength, _sldThickness, _sldGap, _sldAngle, _sldArms;
        private NumericUpDown _numArmOp, _numDotOp;
        private FlatSlider _sldArmOp, _sldDotOp;
        private Button _btnMainColor, _btnOutlineColor, _btnInnerColor, _btnDotColor;
        private CheckBox _chkOutline, _chkInner, _chkDot, _chkTShape;
        private NumericUpDown _numOutlineT, _numInnerT, _numDotSize;
        private ComboBox _cmbShape;

        private Bitmap _bmp;
        private bool _loading;

        private static readonly Color Bg = Color.FromArgb(30, 30, 30);
        private static readonly Color Bg2 = Color.FromArgb(22, 22, 22);
        private static readonly Color InputBg = Color.FromArgb(45, 45, 45);
        private static readonly Color Fg = Color.FromArgb(226, 226, 226);
        private static readonly Color FgDim = Color.FromArgb(140, 140, 140);
        private static readonly Color Accent = Color.FromArgb(76, 194, 255);
        private static readonly Color Line = Color.FromArgb(56, 56, 56);

        public CrosshairDesignerForm(CrosshairSettings cfg, OverlayForm overlay, Action onChanged)
        {
            _cfg = cfg;
            _overlay = overlay;
            _onChanged = onChanged;

            Text = "准星设计器";
            ClientSize = new Size(760, 592);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Microsoft YaHei UI", 9f);
            ShowInTaskbar = false;
            DoubleBuffered = true;

            BuildUi();
            LoadFromStyle();
            Regenerate();
        }

        // ── 界面 ──────────────────────────────────────────────────────

        private void BuildUi()
        {
            Label previewTitle = MakeLabel("实时预览", 10.5f, FontStyle.Bold, Fg);
            previewTitle.Location = new Point(24, 14);
            previewTitle.AutoSize = true;
            Controls.Add(previewTitle);

            _preview = new Panel();
            _preview.Location = new Point(24, 40);
            _preview.Size = new Size(300, 300);
            _preview.BackColor = Bg2;
            _preview.Paint += PaintPreview;
            Controls.Add(_preview);

            Label tip = MakeLabel(
                "所有参数直接对应屏幕像素：长度 15 就是 15 像素，间距 5 就是 5 像素，\r\n" +
                "不受主面板「尺寸」滑块影响。\r\n\r\n" +
                "中心点是锚点：间距从中心点边缘算起，四条臂再从这里向外长。\r\n" +
                "没有中心点时，间距直接从画布中心算。\r\n\r\n" +
                "臂和中心点的透明度相互独立；臂的不透明度同时作用于它的两层描边。\r\n" +
                "中心点颜色默认跟随主体色，单独改过之后就不再跟随。",
                8.5f, FontStyle.Regular, FgDim);
            tip.Location = new Point(24, 352);
            tip.Size = new Size(300, 200);
            tip.AutoSize = false;
            Controls.Add(tip);

            // 预设
            Label presetLbl = MakeLabel("预设", 9f, FontStyle.Regular, FgDim);
            presetLbl.Location = new Point(344, 20);
            presetLbl.Size = new Size(60, 22);
            Controls.Add(presetLbl);

            _cmbPreset = new ComboBox();
            _cmbPreset.Location = new Point(410, 17);
            _cmbPreset.Size = new Size(300, 26);
            _cmbPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbPreset.FlatStyle = FlatStyle.Flat;
            _cmbPreset.BackColor = InputBg;
            _cmbPreset.ForeColor = Fg;
            _cmbPreset.Font = new Font("Microsoft YaHei UI", 9f);
            _cmbPreset.Items.AddRange(CrosshairPresets.Names);
            _cmbPreset.SelectedIndexChanged += OnPresetChanged;
            Controls.Add(_cmbPreset);

            Panel div = new Panel();
            div.Location = new Point(344, 54);
            div.Size = new Size(392, 1);
            div.BackColor = Line;
            Controls.Add(div);

            // 四个基础几何参数
            BuildRow("长度", 68, 0, 40, delegate (int v) { _cfg.Style.Length = v; }, out _numLength, out _sldLength);
            BuildRow("厚度", 106, 1, 10, delegate (int v) { _cfg.Style.Thickness = v; }, out _numThickness, out _sldThickness);
            BuildRow("间距", 144, 0, 20, delegate (int v) { _cfg.Style.Gap = v; }, out _numGap, out _sldGap);
            BuildRow("旋转", 182, 0, 359, delegate (int v) { _cfg.Style.Angle = v; }, out _numAngle, out _sldAngle);
            BuildRow("臂数", 220, 2, 8, delegate (int v) { _cfg.Style.Arms = v; }, out _numArms, out _sldArms);
            BuildRow("臂不透明度", 258, 0, 100, delegate (int v) { _cfg.Style.ArmOpacity = v; }, out _numArmOp, out _sldArmOp);

            // 主体颜色
            Label mainLbl = MakeLabel("主体颜色", 9f, FontStyle.Regular, FgDim);
            mainLbl.Location = new Point(344, 296);
            mainLbl.Size = new Size(70, 22);
            Controls.Add(mainLbl);

            _btnMainColor = MakeColorButton(420, 292);
            _btnMainColor.Click += delegate { PickColor(0); };
            Controls.Add(_btnMainColor);

            // 外描边
            _chkOutline = MakeCheck("外描边", 344, 332);
            _chkOutline.CheckedChanged += delegate { if (!_loading) { _cfg.Style.OutlineEnabled = _chkOutline.Checked; Regenerate(); } };
            Controls.Add(_chkOutline);

            _numOutlineT = MakeNumeric(444, 330, 56, 0, 6);
            _numOutlineT.ValueChanged += delegate { if (!_loading) { _cfg.Style.OutlineThickness = (int)_numOutlineT.Value; Regenerate(); } };
            Controls.Add(_numOutlineT);

            _btnOutlineColor = MakeColorButton(514, 328);
            _btnOutlineColor.Click += delegate { PickColor(1); };
            Controls.Add(_btnOutlineColor);

            // 次描边
            _chkInner = MakeCheck("次描边", 344, 368);
            _chkInner.CheckedChanged += delegate { if (!_loading) { _cfg.Style.InnerEnabled = _chkInner.Checked; Regenerate(); } };
            Controls.Add(_chkInner);

            _numInnerT = MakeNumeric(444, 366, 56, 0, 6);
            _numInnerT.ValueChanged += delegate { if (!_loading) { _cfg.Style.InnerThickness = (int)_numInnerT.Value; Regenerate(); } };
            Controls.Add(_numInnerT);

            _btnInnerColor = MakeColorButton(514, 364);
            _btnInnerColor.Click += delegate { PickColor(2); };
            Controls.Add(_btnInnerColor);

            // 中心点：开关 + 大小 + 形状 + 颜色
            _chkDot = MakeCheck("中心点", 344, 404);
            _chkDot.CheckedChanged += delegate { if (!_loading) { _cfg.Style.DotEnabled = _chkDot.Checked; Regenerate(); } };
            Controls.Add(_chkDot);

            _numDotSize = MakeNumeric(424, 402, 52, 1, 30);
            _numDotSize.ValueChanged += delegate { if (!_loading) { _cfg.Style.DotSize = (int)_numDotSize.Value; Regenerate(); } };
            Controls.Add(_numDotSize);

            _cmbShape = new ComboBox();
            _cmbShape.Location = new Point(484, 401);
            _cmbShape.Size = new Size(84, 26);
            _cmbShape.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbShape.FlatStyle = FlatStyle.Flat;
            _cmbShape.BackColor = InputBg;
            _cmbShape.ForeColor = Fg;
            _cmbShape.Font = new Font("Microsoft YaHei UI", 9f);
            _cmbShape.Items.AddRange(new object[] { "方块", "圆形", "爱心", "三角", "菱形", "五角星" });
            _cmbShape.SelectedIndexChanged += delegate
            {
                if (_loading) return;
                _cfg.Style.CenterShape = _cmbShape.SelectedIndex;
                Regenerate();
            };
            Controls.Add(_cmbShape);

            _btnDotColor = MakeColorButton(574, 400);
            _btnDotColor.Click += delegate { PickColor(3); };
            Controls.Add(_btnDotColor);

            // 中心点独立不透明度
            BuildRow("点不透明度", 440, 0, 100, delegate (int v) { _cfg.Style.DotOpacity = v; }, out _numDotOp, out _sldDotOp);

            // T 形
            _chkTShape = MakeCheck("T 形（隐藏上臂，仅 4 臂有效）", 344, 478);
            _chkTShape.CheckedChanged += delegate { if (!_loading) { _cfg.Style.HideTopArm = _chkTShape.Checked; Regenerate(); } };
            Controls.Add(_chkTShape);

            // 底部
            Panel div2 = new Panel();
            div2.Location = new Point(344, 514);
            div2.Size = new Size(392, 1);
            div2.BackColor = Line;
            Controls.Add(div2);

            Button btnReset = MakeButton("恢复此预设", 344, 530, 130, 34);
            btnReset.Click += delegate
            {
                int idx = _cmbPreset.SelectedIndex;
                if (idx < 0) idx = 0;
                _cfg.Style.CopyFrom(CrosshairPresets.Create(idx));
                LoadFromStyle();
                Regenerate();
            };
            Controls.Add(btnReset);

            Button btnDone = MakeButton("完成", 606, 530, 130, 34);
            btnDone.Click += delegate { Close(); };
            Controls.Add(btnDone);

            FormClosing += delegate
            {
                _cfg.Source = CrosshairSource.Generated;
                _cfg.Save();
                if (_onChanged != null) _onChanged();
            };
        }

        private void BuildRow(string caption, int y, int min, int max, Action<int> apply,
            out NumericUpDown num, out FlatSlider slider)
        {
            Label lbl = MakeLabel(caption, 9f, FontStyle.Regular, FgDim);
            lbl.Location = new Point(344, y + 4);
            lbl.Size = new Size(70, 22);
            Controls.Add(lbl);

            num = MakeNumeric(410, y, 72, min, max);
            Controls.Add(num);

            slider = new FlatSlider();
            slider.Location = new Point(496, y + 1);
            slider.Size = new Size(240, 24);
            slider.BackColor = Bg;
            slider.Minimum = min;
            slider.Maximum = max;
            Controls.Add(slider);

            NumericUpDown cn = num;
            FlatSlider cs = slider;

            cn.ValueChanged += delegate
            {
                if (_loading) return;
                _loading = true;
                cs.SetValueSilently((int)cn.Value);
                _loading = false;
                apply((int)cn.Value);
                Regenerate();
            };

            cs.ValueChanged += delegate
            {
                if (_loading) return;
                _loading = true;
                cn.Value = cs.Value;
                _loading = false;
                apply(cs.Value);
                Regenerate();
            };
        }

        // ── 控件工厂 ──────────────────────────────────────────────────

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

        private NumericUpDown MakeNumeric(int x, int y, int w, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(x, y);
            n.Size = new Size(w, 26);
            // 必须先放大上限再收下限：NumericUpDown 不允许 Minimum > Maximum，
            // 而最大值可能超过默认上限 100（例如旋转角 359）。
            n.Maximum = max;
            n.Minimum = min;
            n.BackColor = InputBg;
            n.ForeColor = Fg;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Font = new Font("Microsoft YaHei UI", 9f);
            n.TextAlign = HorizontalAlignment.Center;
            return n;
        }

        private Button MakeColorButton(int x, int y)
        {
            Button b = new Button();
            b.Location = new Point(x, y);
            b.Size = new Size(100, 28);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(90, 90, 90);
            b.FlatAppearance.BorderSize = 1;
            b.Font = new Font("Consolas", 8f);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private void StyleColorButton(Button b, Color c)
        {
            b.BackColor = Color.FromArgb(255, c.R, c.G, c.B);
            double lum = c.R * 0.299 + c.G * 0.587 + c.B * 0.114;
            b.ForeColor = lum > 140 ? Color.Black : Color.White;
            b.Text = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        // ── 逻辑 ──────────────────────────────────────────────────────

        private void LoadFromStyle()
        {
            _loading = true;

            CrosshairStyle s = _cfg.Style;
            _numLength.Value = Clamp(s.Length, 0, 40);
            _numThickness.Value = Clamp(s.Thickness, 1, 10);
            _numGap.Value = Clamp(s.Gap, 0, 20);
            _numAngle.Value = Clamp(s.Angle, 0, 359);
            _numArms.Value = Clamp(s.Arms, 2, 8);
            _numArmOp.Value = Clamp(s.ArmOpacity, 0, 100);
            _sldLength.SetValueSilently((int)_numLength.Value);
            _sldThickness.SetValueSilently((int)_numThickness.Value);
            _sldGap.SetValueSilently((int)_numGap.Value);
            _sldAngle.SetValueSilently((int)_numAngle.Value);
            _sldArms.SetValueSilently((int)_numArms.Value);
            _sldArmOp.SetValueSilently((int)_numArmOp.Value);

            _chkOutline.Checked = s.OutlineEnabled;
            _chkInner.Checked = s.InnerEnabled;
            _chkDot.Checked = s.DotEnabled;
            _chkTShape.Checked = s.HideTopArm;

            _numOutlineT.Value = Clamp(s.OutlineThickness, 0, 6);
            _numInnerT.Value = Clamp(s.InnerThickness, 0, 6);
            _numDotSize.Value = Clamp(s.DotSize, 1, 30);
            _numDotOp.Value = Clamp(s.DotOpacity, 0, 100);
            _sldDotOp.SetValueSilently((int)_numDotOp.Value);
            _cmbShape.SelectedIndex = Clamp(s.CenterShape, 0, 5);

            StyleColorButton(_btnMainColor, s.MainColor);
            StyleColorButton(_btnOutlineColor, s.OutlineColor);
            StyleColorButton(_btnInnerColor, s.InnerColor);
            StyleColorButton(_btnDotColor, s.DotColor);

            _loading = false;
        }

        private static int Clamp(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private void OnPresetChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            int idx = _cmbPreset.SelectedIndex;
            if (idx < 0) return;

            _cfg.Style.CopyFrom(CrosshairPresets.Create(idx));
            LoadFromStyle();
            Regenerate();
        }

        /// <summary>which: 0=主体 1=外描边 2=次描边 3=中心点</summary>
        private void PickColor(int which)
        {
            CrosshairStyle s = _cfg.Style;
            Color cur;
            switch (which)
            {
                case 1: cur = s.OutlineColor; break;
                case 2: cur = s.InnerColor; break;
                case 3: cur = s.DotColor; break;
                default: cur = s.MainColor; break;
            }

            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.Color = Color.FromArgb(255, cur.R, cur.G, cur.B);
                dlg.FullOpen = true;
                dlg.AnyColor = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                // 保留原来的 alpha：用户可能特意设过半透明的描边色
                Color picked = Color.FromArgb(cur.A, dlg.Color.R, dlg.Color.G, dlg.Color.B);

                switch (which)
                {
                    case 1:
                        s.OutlineColor = picked;
                        break;
                    case 2:
                        s.InnerColor = picked;
                        break;
                    case 3:
                        s.DotColor = picked;
                        break;
                    default:
                        s.MainColor = picked;
                        // 中心点颜色如果之前一直跟着主体，就一起改；单独改过则保持
                        if (s.DotColor == cur) s.DotColor = picked;
                        break;
                }

                StyleColorButton(_btnMainColor, s.MainColor);
                StyleColorButton(_btnOutlineColor, s.OutlineColor);
                StyleColorButton(_btnInnerColor, s.InnerColor);
                StyleColorButton(_btnDotColor, s.DotColor);
                Regenerate();
            }
        }

        private void Regenerate()
        {
            if (_bmp != null)
            {
                _bmp.Dispose();
                _bmp = null;
            }

            try
            {
                _bmp = CrosshairRenderer.Render(_cfg.Style);
            }
            catch
            {
            }

            if (_preview != null) _preview.Invalidate();

            _cfg.Source = CrosshairSource.Generated;
            _overlay.ReloadImage();
        }

        // ── 预览 ──────────────────────────────────────────────────────

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Bg2);

            int cell = 14;
            using (SolidBrush b1 = new SolidBrush(Color.FromArgb(38, 38, 38)))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(48, 48, 48)))
            {
                for (int y = 0; y < _preview.Height; y += cell)
                {
                    for (int x = 0; x < _preview.Width; x += cell)
                    {
                        bool even = ((x / cell) + (y / cell)) % 2 == 0;
                        g.FillRectangle(even ? b1 : b2, x, y, cell, cell);
                    }
                }
            }

            if (_bmp != null && _bmp.Width > 0 && _bmp.Height > 0)
            {
                float availW = _preview.Width - 40f;
                float availH = _preview.Height - 60f;
                float fit = Math.Min(availW / _bmp.Width, availH / _bmp.Height);

                int w, h, x, y;
                string info;

                if (fit >= 1f)
                {
                    // 整数倍放大：源像素和屏幕像素一一对应。
                    // 用非整数倍（比如 5.7×）会把 0.5px 的固有偏移放大成好几个像素，
                    // 看起来就像「四条臂没对齐」，而那其实是像素网格的物理极限。
                    int zoom = (int)Math.Floor(fit);
                    if (zoom > 8) zoom = 8;
                    if (zoom < 1) zoom = 1;

                    w = _bmp.Width * zoom;
                    h = _bmp.Height * zoom;
                    x = (_preview.Width - w) / 2;
                    y = (_preview.Height - h) / 2 - 6;

                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    info = string.Format("{0} × {1} px   ·   放大 {2}×", _bmp.Width, _bmp.Height, zoom);
                }
                else
                {
                    // 准星比预览区还大时才缩小，这时必须用高质量插值
                    w = Math.Max(1, (int)Math.Round(_bmp.Width * fit));
                    h = Math.Max(1, (int)Math.Round(_bmp.Height * fit));
                    x = (_preview.Width - w) / 2;
                    y = (_preview.Height - h) / 2 - 6;

                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    info = string.Format("{0} × {1} px   ·   缩小到 {2:0}%", _bmp.Width, _bmp.Height, fit * 100f);
                }

                g.DrawImage(_bmp, x, y, w, h);

                using (Font f = new Font("Microsoft YaHei UI", 7.5f))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(155, 155, 155)))
                {
                    SizeF sz = g.MeasureString(info, f);
                    g.DrawString(info, f, tb, (_preview.Width - sz.Width) / 2f, _preview.Height - sz.Height - 6f);
                }
            }

            int mcx = _preview.Width / 2;
            int mcy = _preview.Height / 2;
            using (Pen p = new Pen(Color.FromArgb(96, 96, 96)))
            {
                p.DashStyle = DashStyle.Dot;
                g.DrawLine(p, mcx, 4, mcx, _preview.Height - 4);
                g.DrawLine(p, 4, mcy, _preview.Width - 4, mcy);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _bmp != null)
            {
                _bmp.Dispose();
                _bmp = null;
            }
            base.Dispose(disposing);
        }
    }
}
