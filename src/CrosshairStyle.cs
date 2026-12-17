using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CrosshairWidget
{
    /// <summary>
    /// 程序化准星的全部参数。
    /// Length、Thickness、Gap 等几何参数直接以像素为单位，不再乘任何缩放系数。
    /// </summary>
    public class CrosshairStyle
    {
        // 主体
        public int Length = 12;        // 每条臂的长度
        public int Thickness = 2;      // 线宽
        public int Gap = 4;            // 中心到臂内侧的距离
        public int Angle = 0;          // 旋转角度 0-359
        public Color MainColor = Color.FromArgb(255, 60, 255, 140);

        // 外描边（最外圈）
        public bool OutlineEnabled = true;
        public int OutlineThickness = 1;
        public Color OutlineColor = Color.FromArgb(210, 0, 0, 0);

        // 次描边（夹在主体与外描边之间，可做双层配色）
        public bool InnerEnabled = false;
        public int InnerThickness = 1;
        public Color InnerColor = Color.FromArgb(255, 20, 70, 45);

        // 中心点
        public bool DotEnabled = false;
        public int DotSize = 2;
        public Color DotColor;  // 默认跟随 MainColor

        // 不透明度（0-100）。分开控制，互不影响。
        public int ArmOpacity = 100;
        public int DotOpacity = 100;

        // 形状
        public int Arms = 4;              // 臂数：4=十字  3=三叉(120°)  2=一字  5/6=多芒
        public bool HideTopArm = false;   // T 形，仅在 4 臂时生效
        public int CenterShape = 0;       // 0=方块 1=圆 2=爱心 3=三角 4=菱形 5=五角星

        public CrosshairStyle()
        {
            DotColor = MainColor;
        }

        public CrosshairStyle Clone()
        {
            return (CrosshairStyle)MemberwiseClone();
        }

        public void CopyFrom(CrosshairStyle other)
        {
            Length = other.Length;
            Thickness = other.Thickness;
            Gap = other.Gap;
            Angle = other.Angle;
            MainColor = other.MainColor;
            OutlineEnabled = other.OutlineEnabled;
            OutlineThickness = other.OutlineThickness;
            OutlineColor = other.OutlineColor;
            InnerEnabled = other.InnerEnabled;
            InnerThickness = other.InnerThickness;
            InnerColor = other.InnerColor;
            DotEnabled = other.DotEnabled;
            DotSize = other.DotSize;
            DotColor = other.DotColor;
            ArmOpacity = other.ArmOpacity;
            DotOpacity = other.DotOpacity;
            Arms = other.Arms;
            HideTopArm = other.HideTopArm;
            CenterShape = other.CenterShape;
        }
    }

    /// <summary>
    /// 几何绘制。所有元素直接按目标像素尺寸生成，不靠缩放图片，所以任何大小都锐利。
    ///
    /// 层次：外描边(最宽) → 次描边 → 主体(最窄)，三层同中心叠画。
    /// 这样描边只会向外扩，不会吃掉主体的宽度。
    /// </summary>
    public static class CrosshairRenderer
    {
        public static Bitmap Render(CrosshairStyle s)
        {
            if (s == null) throw new ArgumentNullException("s");

            // 全部参数直接当像素用，不再乘任何缩放系数。
            int thickness = Math.Max(1, s.Thickness);
            int length = Math.Max(0, s.Length);
            int gap = Math.Max(0, s.Gap);
            int angle = ((s.Angle % 360) + 360) % 360;
            int oOut = s.OutlineEnabled ? Math.Max(0, s.OutlineThickness) : 0;
            int oIn = s.InnerEnabled ? Math.Max(0, s.InnerThickness) : 0;
            int dotPx = s.DotEnabled ? Math.Max(1, s.DotSize) : 0;
            int armOpacity = ClampPercent(s.ArmOpacity);
            int dotOpacity = ClampPercent(s.DotOpacity);

            int dotHalf = (dotPx + 1) / 2;      // 中心点半径（按像素格向上取整）
            int inner = dotHalf + gap;          // 臂内侧端到画布中心的距离
            int halfT = (thickness + 1) / 2;
            int reach = inner + length + oOut + halfT;

            // 纯中心点准星时，半径由点本身决定
            if (dotPx > 0)
            {
                int dotReach = dotHalf + oOut + oIn;
                if (dotReach > reach) reach = dotReach;
            }
            if (reach < 2) reach = 2;

            // 画布一律取奇数边长：离散镜像中心正好落在中间像素上。
            // 边距留 3px：爱心按下面积重心对齐后，底部尖会比 dotHalf 多伸出约 0.06×size。
            int side = reach * 2 + 6;
            if (side % 2 == 0) side++;
            if (side < 9) side = 9;
            if (side > 4096) side = 4096;

            int cx = side / 2;
            int cy = side / 2;

            bool orthogonal = (angle % 90 == 0) && (s.Arms == 4 || s.Arms == 2);

            // 臂和点分开渲染：它们的不透明度不同，而「直接画半透明色」会让
            // 描边的三层互相叠加变深。做法是每层用不透明色画完整，最后整体乘一次 alpha。
            // 不透明度为 100 时直接合成原图；为 0 时整层跳过，不分配临时位图。
            Bitmap result = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceOver;

                    if (length > 0 && armOpacity > 0)
                    {
                        using (Bitmap arms = new Bitmap(side, side, PixelFormat.Format32bppPArgb))
                        {
                            using (Graphics ag = Graphics.FromImage(arms))
                            {
                                ag.Clear(Color.Transparent);
                                ag.SmoothingMode = orthogonal ? SmoothingMode.None : SmoothingMode.AntiAlias;
                                ag.PixelOffsetMode = PixelOffsetMode.None;

                                if (angle != 0)
                                {
                                    ag.TranslateTransform(cx, cy);
                                    ag.RotateTransform(angle);
                                    ag.TranslateTransform(-cx, -cy);
                                }

                                if (oOut > 0)
                                    DrawCross(ag, s, cx, cy, dotHalf, gap, length,
                                        thickness + 2 * (oIn + oOut), oIn + oOut, s.OutlineColor);

                                if (oIn > 0)
                                    DrawCross(ag, s, cx, cy, dotHalf, gap, length,
                                        thickness + 2 * oIn, oIn, s.InnerColor);

                                DrawCross(ag, s, cx, cy, dotHalf, gap, length,
                                    thickness, 0, s.MainColor);
                            }
                            CompositeLayer(g, arms, armOpacity);
                        }
                    }

                    if (dotPx > 0 && dotOpacity > 0)
                    {
                        using (Bitmap dots = new Bitmap(side, side, PixelFormat.Format32bppPArgb))
                        {
                            using (Graphics dg = Graphics.FromImage(dots))
                            {
                                dg.Clear(Color.Transparent);
                                dg.SmoothingMode = SmoothingMode.AntiAlias;
                                dg.PixelOffsetMode = PixelOffsetMode.None;
                                // 中心点不跟随旋转，始终保持正向（爱心、三角不会歪）
                                DrawDot(dg, s, cx, cy, dotPx, oIn, oOut);
                            }
                            CompositeLayer(g, dots, dotOpacity);
                        }
                    }
                }

                return Trim(result);
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static int ClampPercent(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        private static void CompositeLayer(Graphics target, Bitmap layer, int opacityPercent)
        {
            if (opacityPercent >= 100)
            {
                target.DrawImage(layer, 0, 0);
                return;
            }
            if (opacityPercent <= 0) return;

            using (Bitmap faded = ScaleAlpha(layer, opacityPercent))
            {
                target.DrawImage(faded, 0, 0);
            }
        }

        /// <summary>把整张位图的 alpha 统一乘以 percent%（0–100 之间的值）。</summary>
        private static Bitmap ScaleAlpha(Bitmap src, int percent)
        {
            int w = src.Width;
            int h = src.Height;
            Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(dst))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;

                    float k = ClampPercent(percent) / 100f;
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix00 = 1f;
                    cm.Matrix11 = 1f;
                    cm.Matrix22 = 1f;
                    cm.Matrix33 = k;
                    cm.Matrix44 = 1f;

                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                        g.DrawImage(src, new Rectangle(0, 0, w, h),
                            0, 0, w, h, GraphicsUnit.Pixel, ia);
                    }
                }
                return dst;
            }
            catch
            {
                dst.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 画四条臂 + 必要的中心块。
        /// inner = 中心点半径 + 间距，所以「间距」始终是中心点边缘到臂之间的实际像素数。
        /// </summary>
        private static void DrawCross(Graphics g, CrosshairStyle s, int cx, int cy,
            int dotHalf, int gap, int length, int width, int expand, Color color)
        {
            int arms = s.Arms;
            if (arms < 1) arms = 1;
            if (arms > 12) arms = 12;

            int inner = dotHalf + gap;
            int len = length + expand;          // 描边只向外扩，不侵入间距
            if (len <= 0) return;

            int x0 = cx - width / 2;
            int y0 = cy - width / 2;

            using (SolidBrush b = new SolidBrush(color))
            {
                if (arms == 4)
                {
                    // gap=0 且没有中心点时，中心那一格由下面的中心块负责，
                    // 四条臂必须让开它。否则下臂/右臂会和中心块重叠，
                    // 上臂却到 cy-1 就停，四条臂就差了整整一格。
                    int downStart = cy + inner;
                    int rightStart = cx + inner;
                    bool centerBlock = (!s.DotEnabled && gap == 0);
                    if (centerBlock)
                    {
                        downStart = cy + 1;
                        rightStart = cx + 1;
                    }

                    if (!s.HideTopArm)
                        g.FillRectangle(b, x0, cy - inner - len, width, len);

                    g.FillRectangle(b, x0, downStart, width, len);
                    g.FillRectangle(b, cx - inner - len, y0, len, width);
                    g.FillRectangle(b, rightStart, y0, len, width);

                    if (centerBlock)
                        g.FillRectangle(b, x0, y0, width, width);
                    return;
                }

                double step = 360.0 / arms;
                for (int i = 0; i < arms; i++)
                {
                    GraphicsState st = g.Save();
                    try
                    {
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform((float)(i * step));
                        g.FillRectangle(b, -width / 2f, -inner - len, width, len);
                    }
                    finally
                    {
                        g.Restore(st);
                    }
                }
            }
        }

        private static void DrawDot(Graphics g, CrosshairStyle s, int cx, int cy,
            int dotPx, int oIn, int oOut)
        {
            if (oOut > 0)
                FillShape(g, cx, cy, dotPx + 2 * (oIn + oOut), s.CenterShape, s.OutlineColor);
            if (oIn > 0)
                FillShape(g, cx, cy, dotPx + 2 * oIn, s.CenterShape, s.InnerColor);
            FillShape(g, cx, cy, dotPx, s.CenterShape, s.DotColor);
        }

        /// <summary>
        /// 中心图形。0=方块 1=圆 2=爱心 3=正三角 4=菱形 5=五角星。
        /// 方块走整数矩形保持锐利，其余曲线图形临时切抗锯齿。
        /// </summary>
        private static void FillShape(Graphics g, int cx, int cy, int size, int shape, Color color)
        {
            int half = size / 2;

            if (shape <= 0)
            {
                using (SolidBrush b = new SolidBrush(color))
                {
                    g.FillRectangle(b, cx - half, cy - half, size, size);
                }
                return;
            }

            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (SolidBrush b = new SolidBrush(color))
                {
                    switch (shape)
                    {
                        case 1:
                            g.FillEllipse(b, cx - half, cy - half, size, size);
                            break;
                        case 2:
                            g.FillPolygon(b, HeartPoints(cx, cy, size));
                            break;
                        case 3:
                            g.FillPolygon(b, RegularPolygon(cx, cy, size / 2.0, 3, -90));
                            break;
                        case 4:
                            g.FillPolygon(b, RegularPolygon(cx, cy, size / 2.0, 4, -90));
                            break;
                        case 5:
                            g.FillPolygon(b, StarPoints(cx, cy, size / 2.0, 5));
                            break;
                        default:
                            g.FillEllipse(b, cx - half, cy - half, size, size);
                            break;
                    }
                }
            }
            finally
            {
                g.SmoothingMode = old;
            }
        }

        private static PointF[] RegularPolygon(float cx, float cy, double radius, int sides, double startDeg)
        {
            PointF[] pts = new PointF[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = (startDeg + i * 360.0 / sides) * Math.PI / 180.0;
                pts[i] = new PointF(
                    (float)(cx + Math.Cos(a) * radius),
                    (float)(cy + Math.Sin(a) * radius));
            }
            return pts;
        }

        private static PointF[] StarPoints(float cx, float cy, double outer, int points)
        {
            PointF[] pts = new PointF[points * 2];
            double inner = outer * 0.42;
            for (int i = 0; i < points * 2; i++)
            {
                double a = (-90.0 + i * 180.0 / points) * Math.PI / 180.0;
                double r = (i % 2 == 0) ? outer : inner;
                pts[i] = new PointF(
                    (float)(cx + Math.Cos(a) * r),
                    (float)(cy + Math.Sin(a) * r));
            }
            return pts;
        }

        /// <summary>
        /// 爱心用经典参数方程采样成多边形：
        ///   x = 16·sin³t
        ///   y = 13cos t − 5cos2t − 2cos3t − cos4t
        /// 参数域约 x∈[-16,16]、y∈[-17,12]，按 32 归一化。
        ///
        /// 纵向对齐用「面积重心」而不是「外接框中心」：
        /// 心形上宽下尖，多边形重心公式算出的重心 sy = 0.80，
        /// 而外接框中点是 -2.54 —— 两者差 3.3 个单位。
        /// 按外接框居中会让爱心看起来偏上（size=9 时约 0.93px）。
        /// </summary>
        private static PointF[] HeartPoints(float cx, float cy, double size)
        {
            const int N = 56;
            const double Y_CENTER = 0.80;   // 面积重心，不是外接框中点

            PointF[] pts = new PointF[N];
            double k = size / 32.0;

            for (int i = 0; i < N; i++)
            {
                double t = i * 2.0 * Math.PI / N;
                double sx = 16.0 * Math.Pow(Math.Sin(t), 3);
                double sy = 13.0 * Math.Cos(t)
                          - 5.0 * Math.Cos(2 * t)
                          - 2.0 * Math.Cos(3 * t)
                          - Math.Cos(4 * t);
                pts[i] = new PointF(
                    (float)(cx + sx * k),
                    (float)(cy - (sy - Y_CENTER) * k));
            }
            return pts;
        }

        /// <summary>
        /// 裁掉四周空白，但**必须保持绘制中心不动**。
        ///
        /// 早先的做法是紧贴内容边界裁（minX..maxX），这对手性对称的四臂十字没问题，
        /// 但三叉（上臂到顶、下面两臂只到 0.5 倍远）和 T 形（没有上臂）都不对称，
        /// 裁完中心就偏了，准星会整体偏离屏幕中央。
        /// 现在改为以绘制中心为基准向两侧取相同距离，中心恒定落在新位图正中。
        /// </summary>
        private static Bitmap Trim(Bitmap src)
        {
            int w = src.Width;
            int h = src.Height;
            int cx = w / 2;
            int cy = h / 2;

            int minX = w, minY = h, maxX = -1, maxY = -1;

            BitmapData data = src.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int stride = data.Stride;
                byte[] buf = new byte[stride * h];
                Marshal.Copy(data.Scan0, buf, 0, buf.Length);

                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        // 预乘格式下 alpha 仍在第 4 字节
                        if (buf[row + x * 4 + 3] != 0)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
            }
            finally
            {
                src.UnlockBits(data);
            }

            if (maxX < 0 || maxY < 0) return src;   // 全透明，保持原样

            int halfW = Math.Max(cx - minX, maxX - cx) + 1;
            int halfH = Math.Max(cy - minY, maxY - cy) + 1;
            if (halfW > cx) halfW = cx;
            if (halfH > cy) halfH = cy;

            int newW = halfW * 2;
            int newH = halfH * 2;
            if (newW == w && newH == h) return src;

            Rectangle r = new Rectangle(cx - halfW, cy - halfH, newW, newH);
            Bitmap dst = src.Clone(r, PixelFormat.Format32bppPArgb);
            src.Dispose();
            return dst;
        }
    }

    /// <summary>内置预设，参数参照 CS2 / Valorant / 守望先锋的常见配置。</summary>
    public static class CrosshairPresets
    {
        public static readonly string[] Names = new string[]
        {
            "CS2 经典绿",
            "CS2 细线",
            "Valorant 青色",
            "Valorant 圆点",
            "守望先锋绿点",
            "T 形准星",
            "粗白十字",
            "X 形准星",
            "空心双线",
            "OW 三叉 120°",
            "爱心准星",
            "一字准星"
        };

        public static CrosshairStyle Create(int index)
        {
            CrosshairStyle s = new CrosshairStyle();

            switch (index)
            {
                case 0: // CS2 经典绿
                    s.Length = 8; s.Thickness = 2; s.Gap = 3;
                    s.MainColor = Color.FromArgb(255, 0, 255, 0);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    s.OutlineColor = Color.FromArgb(210, 0, 0, 0);
                    break;

                case 1: // CS2 细线
                    s.Length = 13; s.Thickness = 1; s.Gap = 4;
                    s.MainColor = Color.FromArgb(255, 0, 255, 128);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 2: // Valorant 青色
                    s.Length = 14; s.Thickness = 2; s.Gap = 5;
                    s.MainColor = Color.FromArgb(255, 0, 255, 209);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 3: // Valorant 圆点
                    s.Length = 0; s.Thickness = 2; s.Gap = 0;
                    s.DotEnabled = true; s.DotSize = 4;
                    s.MainColor = Color.FromArgb(255, 0, 255, 209);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 4: // 守望先锋绿点
                    s.Length = 0;
                    s.DotEnabled = true; s.DotSize = 5;
                    s.MainColor = Color.FromArgb(255, 90, 255, 90);
                    s.OutlineEnabled = false;
                    s.HideTopArm = true;
                    break;

                case 5: // T 形
                    s.Length = 10; s.Thickness = 2; s.Gap = 4;
                    s.HideTopArm = true;
                    s.MainColor = Color.FromArgb(255, 255, 255, 255);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 6: // 粗白十字
                    s.Length = 14; s.Thickness = 4; s.Gap = 5;
                    s.MainColor = Color.FromArgb(255, 255, 255, 255);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 7: // X 形
                    s.Length = 10; s.Thickness = 2; s.Gap = 4; s.Angle = 45;
                    s.MainColor = Color.FromArgb(255, 255, 140, 0);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    break;

                case 8: // 空心双线
                    s.Length = 15; s.Thickness = 1; s.Gap = 5;
                    s.MainColor = Color.FromArgb(255, 255, 255, 255);
                    s.InnerEnabled = true; s.InnerThickness = 1;
                    s.InnerColor = Color.FromArgb(255, 255, 60, 60);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    s.DotEnabled = true; s.DotSize = 2;
                    break;

                case 9: // OW 三叉 120°
                    s.Arms = 3;
                    s.Length = 14; s.Thickness = 3; s.Gap = 5;
                    s.MainColor = Color.FromArgb(255, 90, 255, 90);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    s.OutlineColor = Color.FromArgb(210, 0, 0, 0);
                    break;

                case 10: // 爱心准星
                    s.Length = 0; s.Thickness = 2; s.Gap = 0;
                    s.DotEnabled = true; s.DotSize = 10; s.CenterShape = 2;
                    s.MainColor = Color.FromArgb(255, 255, 105, 180);
                    s.DotColor = Color.FromArgb(255, 255, 105, 180);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    s.OutlineColor = Color.FromArgb(215, 70, 10, 40);
                    break;

                case 11: // 一字准星（连续横线）
                    s.Arms = 2; s.Angle = 90;
                    s.Length = 20; s.Thickness = 2; s.Gap = 0;
                    s.MainColor = Color.FromArgb(255, 0, 255, 200);
                    s.OutlineEnabled = true; s.OutlineThickness = 1;
                    s.OutlineColor = Color.FromArgb(210, 0, 0, 0);
                    break;
            }

            if (s.DotColor.IsEmpty) s.DotColor = s.MainColor;
            return s;
        }
    }
}
