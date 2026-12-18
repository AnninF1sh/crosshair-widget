using System;
using System.Collections.Generic;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace CrosshairSpikeUwp
{
    /// <summary>
    /// 把完整准星参数渲染成 UWP XAML 矢量图形。
    /// 几何规则与 Win32 版的 CrosshairRenderer 对齐：参数即像素、描边只向外扩、
    /// 臂与中心点各自成组并独立应用不透明度。
    /// </summary>
    public static class CrosshairVectorRenderer
    {
        public static int ComputeSide(CrosshairStyle s)
        {
            int thickness = Math.Max(1, s.Thickness);
            int length = Math.Max(0, s.Length);
            int gap = Math.Max(0, s.Gap);
            int oOut = s.OutlineEnabled ? Math.Max(0, s.OutlineThickness) : 0;
            int oIn = s.InnerEnabled ? Math.Max(0, s.InnerThickness) : 0;
            int dotPx = s.DotEnabled ? Math.Max(1, s.DotSize) : 0;

            int dotHalf = (dotPx + 1) / 2;
            int inner = dotHalf + gap;
            int halfT = (thickness + 1) / 2;
            int reach = inner + length + oOut + halfT;
            if (dotPx > 0)
            {
                int dotReach = dotHalf + oOut + oIn;
                if (dotReach > reach) reach = dotReach;
            }
            if (reach < 2) reach = 2;
            int side = reach * 2 + 6;
            if (side % 2 == 0) side++;
            if (side < 9) side = 9;
            if (side > 4096) side = 4096;
            return side;
        }

        public static void Render(Canvas target, CrosshairStyle s, double cx, double cy)
        {
            target.Children.Clear();

            int thickness = Math.Max(1, s.Thickness);
            int length = Math.Max(0, s.Length);
            int gap = Math.Max(0, s.Gap);
            int angle = ((s.Angle % 360) + 360) % 360;
            int oOut = s.OutlineEnabled ? Math.Max(0, s.OutlineThickness) : 0;
            int oIn = s.InnerEnabled ? Math.Max(0, s.InnerThickness) : 0;
            int dotPx = s.DotEnabled ? Math.Max(1, s.DotSize) : 0;
            int armOpacity = ClampPercent(s.ArmOpacity);
            int dotOpacity = ClampPercent(s.DotOpacity);
            int dotHalf = (dotPx + 1) / 2;

            if (length > 0 && armOpacity > 0)
            {
                Canvas arms = NewLayer(target, armOpacity);
                target.Children.Add(arms);

                if (oOut > 0)
                    AddCross(arms, s, cx, cy, dotHalf, gap, length,
                        thickness + 2 * (oIn + oOut), oIn + oOut, s.OutlineColor, angle);
                if (oIn > 0)
                    AddCross(arms, s, cx, cy, dotHalf, gap, length,
                        thickness + 2 * oIn, oIn, s.InnerColor, angle);
                AddCross(arms, s, cx, cy, dotHalf, gap, length,
                    thickness, 0, s.MainColor, angle);
            }

            if (dotPx > 0 && dotOpacity > 0)
            {
                Canvas dots = NewLayer(target, dotOpacity);
                target.Children.Add(dots);
                int icx = (int)Math.Round(cx);
                int icy = (int)Math.Round(cy);
                if (oOut > 0)
                    AddShape(dots, icx, icy, dotPx + 2 * (oIn + oOut), s.CenterShape, s.OutlineColor);
                if (oIn > 0)
                    AddShape(dots, icx, icy, dotPx + 2 * oIn, s.CenterShape, s.InnerColor);
                AddShape(dots, icx, icy, dotPx, s.CenterShape, s.DotColor);
            }
        }

        private static Canvas NewLayer(Canvas parent, int opacityPercent)
        {
            return new Canvas
            {
                Width = parent.Width,
                Height = parent.Height,
                Opacity = opacityPercent / 100.0,
                IsHitTestVisible = false
            };
        }

        private static int ClampPercent(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        private static void AddCross(Canvas canvas, CrosshairStyle s, double cx, double cy,
            int dotHalf, int gap, int length, int width, int expand, Color color, int angle)
        {
            int arms = s.Arms;
            if (arms < 1) arms = 1;
            if (arms > 12) arms = 12;

            int inner = dotHalf + gap;
            int len = length + expand;
            if (len <= 0) return;

            SolidColorBrush brush = new SolidColorBrush(color);

            if (arms == 4)
            {
                int icx = (int)Math.Round(cx);
                int icy = (int)Math.Round(cy);
                int x0 = icx - width / 2;
                int y0 = icy - width / 2;
                bool centerBlock = !s.DotEnabled && gap == 0;

                if (!s.HideTopArm)
                    AddRect(canvas, x0, icy - inner - len, width, len, brush, icx, icy, angle);
                int downStart = centerBlock ? icy + 1 : icy + inner;
                AddRect(canvas, x0, downStart, width, len, brush, icx, icy, angle);
                AddRect(canvas, icx - inner - len, y0, len, width, brush, icx, icy, angle);
                int rightStart = centerBlock ? icx + 1 : icx + inner;
                AddRect(canvas, rightStart, y0, len, width, brush, icx, icy, angle);
                if (centerBlock)
                    AddRect(canvas, x0, y0, width, width, brush, icx, icy, angle);
                return;
            }

            double step = 360.0 / arms;
            for (int i = 0; i < arms; i++)
            {
                double left = cx - width / 2.0;
                double top = cy - inner - len;
                double rot = angle + i * step;
                var rect = new Rectangle
                {
                    Width = width,
                    Height = len,
                    Fill = brush,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(rect, left);
                Canvas.SetTop(rect, top);
                if (rot != 0.0)
                {
                    rect.RenderTransform = new RotateTransform
                    {
                        CenterX = cx - left,
                        CenterY = cy - top,
                        Angle = rot
                    };
                }
                canvas.Children.Add(rect);
            }
        }

        private static void AddRect(Canvas canvas, double left, double top, double width, double height,
            Brush brush, double centerX, double centerY, int angle)
        {
            var rect = new Rectangle
            {
                Width = width,
                Height = height,
                Fill = brush,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
            if (angle != 0)
            {
                rect.RenderTransform = new RotateTransform
                {
                    CenterX = centerX - left,
                    CenterY = centerY - top,
                    Angle = angle
                };
            }
            canvas.Children.Add(rect);
        }

        private static void AddShape(Canvas canvas, int cx, int cy, int size, int shape, Color color)
        {
            int half = size / 2;
            SolidColorBrush brush = new SolidColorBrush(color);

            if (shape <= 0)
            {
                var rect = new Rectangle { Width = size, Height = size, Fill = brush, IsHitTestVisible = false };
                Canvas.SetLeft(rect, cx - half);
                Canvas.SetTop(rect, cy - half);
                canvas.Children.Add(rect);
                return;
            }

            switch (shape)
            {
                case 1:
                {
                    var ellipse = new Ellipse { Width = size, Height = size, Fill = brush, IsHitTestVisible = false };
                    Canvas.SetLeft(ellipse, cx - half);
                    Canvas.SetTop(ellipse, cy - half);
                    canvas.Children.Add(ellipse);
                    break;
                }
                case 2:
                    canvas.Children.Add(MakePolygon(HeartPoints(cx, cy, size), brush));
                    break;
                case 3:
                    canvas.Children.Add(MakePolygon(RegularPolygon(cx, cy, size / 2.0, 3, -90), brush));
                    break;
                case 4:
                    canvas.Children.Add(MakePolygon(RegularPolygon(cx, cy, size / 2.0, 4, -90), brush));
                    break;
                case 5:
                    canvas.Children.Add(MakePolygon(StarPoints(cx, cy, size / 2.0, 5), brush));
                    break;
                default:
                {
                    var ellipse = new Ellipse { Width = size, Height = size, Fill = brush, IsHitTestVisible = false };
                    Canvas.SetLeft(ellipse, cx - half);
                    Canvas.SetTop(ellipse, cy - half);
                    canvas.Children.Add(ellipse);
                    break;
                }
            }
        }

        private static Polygon MakePolygon(IEnumerable<Point> points, Brush brush)
        {
            var polygon = new Polygon { Fill = brush, IsHitTestVisible = false };
            foreach (Point p in points) polygon.Points.Add(p);
            return polygon;
        }

        private static Point[] RegularPolygon(double cx, double cy, double radius, int sides, double startDeg)
        {
            Point[] pts = new Point[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = (startDeg + i * 360.0 / sides) * Math.PI / 180.0;
                pts[i] = new Point(cx + Math.Cos(a) * radius, cy + Math.Sin(a) * radius);
            }
            return pts;
        }

        private static Point[] StarPoints(double cx, double cy, double outer, int points)
        {
            Point[] pts = new Point[points * 2];
            double inner = outer * 0.42;
            for (int i = 0; i < points * 2; i++)
            {
                double a = (-90.0 + i * 180.0 / points) * Math.PI / 180.0;
                double r = (i % 2 == 0) ? outer : inner;
                pts[i] = new Point(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r);
            }
            return pts;
        }

        private static Point[] HeartPoints(double cx, double cy, double size)
        {
            const int N = 56;
            const double Y_CENTER = 0.80;
            Point[] pts = new Point[N];
            double k = size / 32.0;
            for (int i = 0; i < N; i++)
            {
                double t = i * 2.0 * Math.PI / N;
                double sinT = Math.Sin(t);
                double sx = 16.0 * sinT * sinT * sinT;
                double sy = 13.0 * Math.Cos(t)
                          - 5.0 * Math.Cos(2 * t)
                          - 2.0 * Math.Cos(3 * t)
                          - Math.Cos(4 * t);
                pts[i] = new Point(cx + sx * k, cy - (sy - Y_CENTER) * k);
            }
            return pts;
        }
    }
}
