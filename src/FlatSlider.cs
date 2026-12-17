using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CrosshairWidget
{
    /// <summary>暗色扁平滑块。TrackBar 不支持自定义配色，所以自己画一个。</summary>
    public class FlatSlider : Control
    {
        private int _min;
        private int _max = 100;
        private int _value;
        private bool _dragging;

        public event EventHandler ValueChanged;

        private static readonly Color TrackColor = Color.FromArgb(58, 58, 58);
        private static readonly Color FillColor = Color.FromArgb(76, 194, 255);

        public FlatSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            Height = 24;
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_value < _min) _value = _min; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = value; if (_value > _max) _value = _max; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = value;
                if (v < _min) v = _min;
                if (v > _max) v = _max;
                if (v == _value) return;
                _value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>静默赋值，不触发 ValueChanged（用于和输入框双向同步时防止递归）。</summary>
        public void SetValueSilently(int value)
        {
            int v = value;
            if (v < _min) v = _min;
            if (v > _max) v = _max;
            if (v == _value) return;
            _value = v;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int cy = Height / 2;
            int left = 7;
            int right = Width - 7;
            if (right <= left) return;

            using (Pen p = new Pen(TrackColor, 4f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, left, cy, right, cy);
            }

            double t = (_max > _min) ? (double)(_value - _min) / (_max - _min) : 0;
            int px = left + (int)Math.Round((right - left) * t);

            if (px > left)
            {
                using (Pen p = new Pen(FillColor, 4f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, left, cy, px, cy);
                }
            }

            using (SolidBrush b = new SolidBrush(FillColor))
            {
                g.FillEllipse(b, px - 6, cy - 6, 12, 12);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _dragging = true;
            ApplyFromX(e.X);
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) ApplyFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        private void ApplyFromX(int x)
        {
            int left = 7;
            int right = Width - 7;
            if (right <= left) return;

            double t = (double)(x - left) / (right - left);
            if (t < 0) t = 0;
            if (t > 1) t = 1;

            Value = _min + (int)Math.Round((_max - _min) * t);
        }
    }
}
