using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

namespace CrosshairWidget
{
    /// <summary>准星从哪里来：上传的图片，还是参数化生成。</summary>
    public enum CrosshairSource
    {
        Image = 0,
        Generated = 1
    }

    /// <summary>
    /// 配置项 + 读写 + 准星图片加载。
    /// 数据落在 %AppData%\CrosshairWidget\ 下，纯本地，不联网。
    /// </summary>
    public class CrosshairSettings
    {
        public static readonly string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CrosshairWidget");

        public static readonly string ImagePath = Path.Combine(AppDir, "crosshair.png");
        public static readonly string ConfigPath = Path.Combine(AppDir, "settings.ini");

        // ── 参数 ──────────────────────────────────────────────────────
        public CrosshairSource Source = CrosshairSource.Generated;
        public CrosshairStyle Style = CrosshairPresets.Create(0);

        public int TargetSize = 64;        // 准星整体尺寸（生成器模式下相当于缩放基准）
        public int Opacity = 100;          // 0-100
        public int OffsetX = 0;            // 相对屏幕中心的偏移
        public int OffsetY = 0;
        public bool PixelSharp = false;    // 最近邻缩放，保留像素风
        public bool HideOnRightClick = true;
        // 默认开启：准星不出现在截图和录屏画面里。
        public bool HideInCapture = true;
        public bool Visible = true;
        public bool OnlyWhenFullscreen = false;

        // ── 读写 ──────────────────────────────────────────────────────
        public void Save()
        {
            string tmp = ConfigPath + ".tmp";
            try
            {
                if (!Directory.Exists(AppDir)) Directory.CreateDirectory(AppDir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# CrosshairWidget 配置");
                sb.AppendLine("size=" + TargetSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("opacity=" + Opacity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("offsetx=" + OffsetX.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("offsety=" + OffsetY.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pixelsharp=" + (PixelSharp ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("hideonright=" + (HideOnRightClick ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("hideincapture=" + (HideInCapture ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("visible=" + (Visible ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("onlyfullscreen=" + (OnlyWhenFullscreen ? 1 : 0).ToString(CultureInfo.InvariantCulture));

                // 准星来源与生成器参数
                sb.AppendLine("source=" + (Source == CrosshairSource.Generated ? "gen" : "img"));
                sb.AppendLine("slen=" + Style.Length.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sthick=" + Style.Thickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sgap=" + Style.Gap.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sangle=" + Style.Angle.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("smain=" + ColorToString(Style.MainColor));
                sb.AppendLine("souter=" + (Style.OutlineEnabled ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("soutert=" + Style.OutlineThickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("souterc=" + ColorToString(Style.OutlineColor));
                sb.AppendLine("sinner=" + (Style.InnerEnabled ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sinnert=" + Style.InnerThickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sinnerc=" + ColorToString(Style.InnerColor));
                sb.AppendLine("sdot=" + (Style.DotEnabled ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sdotsz=" + Style.DotSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sdotc=" + ColorToString(Style.DotColor));
                sb.AppendLine("stshape=" + (Style.HideTopArm ? 1 : 0).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sarms=" + Style.Arms.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sshape=" + Style.CenterShape.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sarmop=" + Style.ArmOpacity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sdotop=" + Style.DotOpacity.ToString(CultureInfo.InvariantCulture));

                // 先完整写入临时文件，再替换正式配置，避免写入中途退出导致配置只剩半截。
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(ConfigPath))
                {
                    try
                    {
                        File.Replace(tmp, ConfigPath, null);
                    }
                    catch
                    {
                        File.Copy(tmp, ConfigPath, true);
                        File.Delete(tmp);
                    }
                }
                else
                {
                    File.Move(tmp, ConfigPath);
                }
            }
            catch
            {
                // 配置写不进去不该影响使用
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        public static CrosshairSettings Load()
        {
            CrosshairSettings s = new CrosshairSettings();
            bool hasSourceKey = false;
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    if (File.Exists(ImagePath)) s.Source = CrosshairSource.Image;
                    return s;
                }
                string[] lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        // 范围必须和设置面板里 NumericUpDown 的 Min/Max 保持一致，
                        // 否则配置文件被手改过之后赋值会抛 ArgumentOutOfRange。
                        case "size": s.TargetSize = ClampInt(val, s.TargetSize, 8, 512); break;
                        case "opacity": s.Opacity = ClampInt(val, s.Opacity, 0, 100); break;
                        case "offsetx": s.OffsetX = ClampInt(val, s.OffsetX, -1000, 1000); break;
                        case "offsety": s.OffsetY = ClampInt(val, s.OffsetY, -1000, 1000); break;
                        case "pixelsharp": s.PixelSharp = val == "1"; break;
                        case "hideonright": s.HideOnRightClick = val == "1"; break;
                        case "hideincapture": s.HideInCapture = val == "1"; break;
                        case "visible": s.Visible = val == "1"; break;
                        case "onlyfullscreen": s.OnlyWhenFullscreen = val == "1"; break;

                        case "source": s.Source = val == "gen" ? CrosshairSource.Generated : CrosshairSource.Image; hasSourceKey = true; break;
                        case "slen": s.Style.Length = ClampInt(val, s.Style.Length, 0, 40); break;
                        case "sthick": s.Style.Thickness = ClampInt(val, s.Style.Thickness, 1, 10); break;
                        case "sgap": s.Style.Gap = ClampInt(val, s.Style.Gap, 0, 20); break;
                        case "sangle": s.Style.Angle = ClampInt(val, s.Style.Angle, 0, 359); break;
                        case "smain": s.Style.MainColor = ParseColor(val, s.Style.MainColor); break;
                        case "souter": s.Style.OutlineEnabled = val == "1"; break;
                        case "soutert": s.Style.OutlineThickness = ClampInt(val, s.Style.OutlineThickness, 0, 6); break;
                        case "souterc": s.Style.OutlineColor = ParseColor(val, s.Style.OutlineColor); break;
                        case "sinner": s.Style.InnerEnabled = val == "1"; break;
                        case "sinnert": s.Style.InnerThickness = ClampInt(val, s.Style.InnerThickness, 0, 6); break;
                        case "sinnerc": s.Style.InnerColor = ParseColor(val, s.Style.InnerColor); break;
                        case "sdot": s.Style.DotEnabled = val == "1"; break;
                        case "sdotsz": s.Style.DotSize = ClampInt(val, s.Style.DotSize, 1, 30); break;
                        case "sdotc": s.Style.DotColor = ParseColor(val, s.Style.DotColor); break;
                        case "stshape": s.Style.HideTopArm = val == "1"; break;
                        case "sarms": s.Style.Arms = ClampInt(val, s.Style.Arms, 2, 8); break;
                        case "sshape": s.Style.CenterShape = ClampInt(val, s.Style.CenterShape, 0, 5); break;
                        case "sarmop": s.Style.ArmOpacity = ClampInt(val, s.Style.ArmOpacity, 0, 100); break;
                        case "sdotop": s.Style.DotOpacity = ClampInt(val, s.Style.DotOpacity, 0, 100); break;
                    }
                }
            }
            catch
            {
            }

            // 老版本配置没有 source 键：已存过图片就沿用图片，否则走生成器
            if (!hasSourceKey && File.Exists(ImagePath))
                s.Source = CrosshairSource.Image;

            return s;
        }

        private static int ClampInt(string text, int fallback, int lo, int hi)
        {
            int v;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return fallback;
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static string ColorToString(Color c)
        {
            return c.A.ToString(CultureInfo.InvariantCulture) + ","
                 + c.R.ToString(CultureInfo.InvariantCulture) + ","
                 + c.G.ToString(CultureInfo.InvariantCulture) + ","
                 + c.B.ToString(CultureInfo.InvariantCulture);
        }

        private static Color ParseColor(string text, Color fallback)
        {
            try
            {
                string[] parts = text.Split(',');
                if (parts.Length != 4) return fallback;
                int a = ClampInt(parts[0], fallback.A, 0, 255);
                int r = ClampInt(parts[1], fallback.R, 0, 255);
                int g = ClampInt(parts[2], fallback.G, 0, 255);
                int b = ClampInt(parts[3], fallback.B, 0, 255);
                return Color.FromArgb(a, r, g, b);
            }
            catch
            {
                return fallback;
            }
        }

        // ── 图片 ──────────────────────────────────────────────────────
        public bool HasCustomImage
        {
            get { return File.Exists(ImagePath); }
        }

        /// <summary>把用户选的图片复制进 AppData，避免源文件被移动/删除后失效。</summary>
        public void ImportImage(string sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath)) throw new ArgumentException("sourcePath");

            string sourceFull = Path.GetFullPath(sourcePath);
            string targetFull = Path.GetFullPath(ImagePath);

            // 先完整解码一次做校验：损坏或不支持的图片不会覆盖掉原来还能用的准星。
            using (FileStream fs = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (Image img = Image.FromStream(fs, false, true))
            {
                if (img.Width <= 0 || img.Height <= 0 || img.Width > 8192 || img.Height > 8192)
                    throw new InvalidDataException("图片尺寸超出支持范围（最大 8192 × 8192）。");
            }

            if (string.Equals(sourceFull, targetFull, StringComparison.OrdinalIgnoreCase)) return;
            if (!Directory.Exists(AppDir)) Directory.CreateDirectory(AppDir);
            File.Copy(sourcePath, ImagePath, true);
        }

        /// <summary>加载准星位图：按当前来源返回生成结果或磁盘图片。</summary>
        public Bitmap LoadCrosshairBitmap()
        {
            if (Source == CrosshairSource.Generated)
            {
                try
                {
                    Bitmap gen = CrosshairRenderer.Render(Style);
                    if (gen != null) return gen;
                }
                catch
                {
                    // 参数异常时退回图片方案，不要让准星整个消失
                }
            }

            Bitmap result = TryLoadFromDisk(ImagePath);
            if (result != null) return result;
            return CreateDefaultCrosshair();
        }

        /// <summary>给界面用的一句话状态描述。</summary>
        public string SourceDisplayName()
        {
            if (Source == CrosshairSource.Generated) return "设计器生成";
            if (File.Exists(ImagePath)) return "crosshair.png";
            return "内置默认十字";
        }

        private static Bitmap TryLoadFromDisk(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                // 用 MemoryStream 读取，避免 GDI+ 长期锁住文件
                byte[] buf;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    buf = new byte[fs.Length];
                    int total = 0;
                    while (total < buf.Length)
                    {
                        int n = fs.Read(buf, total, buf.Length - total);
                        if (n <= 0) break;
                        total += n;
                    }
                }
                using (MemoryStream ms = new MemoryStream(buf))
                using (Image img = Image.FromStream(ms))
                {
                    Bitmap bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height),
                            0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
                    }
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>内置准星：4 段白色十字 + 深色描边 + 中心点，边缘全透明。</summary>
        public static Bitmap CreateDefaultCrosshair()
        {
            const int S = 64;
            Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.None;

                int c = S / 2;
                int gap = 6;        // 中心留空
                int armLen = 18;    // 每条臂长
                int thick = 4;

                Color outline = Color.FromArgb(210, 0, 0, 0);
                Color fill = Color.FromArgb(255, 0, 255, 140);

                // 描边（先画粗的深色）
                using (Pen p = new Pen(outline, thick + 2))
                {
                    g.DrawLine(p, c, c - gap - armLen, c, c - gap);
                    g.DrawLine(p, c, c + gap, c, c + gap + armLen);
                    g.DrawLine(p, c - gap - armLen, c, c - gap, c);
                    g.DrawLine(p, c + gap, c, c + gap + armLen, c);
                }
                // 主体
                using (Pen p = new Pen(fill, thick))
                {
                    g.DrawLine(p, c, c - gap - armLen, c, c - gap);
                    g.DrawLine(p, c, c + gap, c, c + gap + armLen);
                    g.DrawLine(p, c - gap - armLen, c, c - gap, c);
                    g.DrawLine(p, c + gap, c, c + gap + armLen, c);
                }
                // 中心点
                using (SolidBrush b = new SolidBrush(fill))
                {
                    g.FillRectangle(b, c - 1, c - 1, 2, 2);
                }
            }
            return bmp;
        }
    }
}
