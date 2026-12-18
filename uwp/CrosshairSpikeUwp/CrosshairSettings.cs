using System;
using System.Globalization;
using System.IO;
using System.Text;
using Windows.Storage;
using Windows.UI;

namespace CrosshairSpikeUwp
{
    public enum CrosshairSource
    {
        Image = 0,
        Generated = 1
    }

    /// <summary>UWP 版的本地配置与图片路径管理。全部保存在应用自己的 LocalFolder 中。</summary>
    public class CrosshairSettings
    {
        public static string AppDir
        {
            get { return Path.Combine(ApplicationData.Current.LocalFolder.Path, "CrosshairWidget"); }
        }

        public static string ImagePath
        {
            get { return Path.Combine(AppDir, "crosshair.png"); }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(AppDir, "settings.ini"); }
        }

        public CrosshairSource Source = CrosshairSource.Generated;
        public CrosshairStyle Style = CrosshairPresets.Create(0);

        public int TargetSize = 64;        // 图片整体尺寸（像素）
        public int Opacity = 100;          // 整体透明度 0-100
        public int OffsetX = 0;            // 相对屏幕中心的偏移
        public int OffsetY = 0;
        public bool PixelSharp = false;    // 图片放大的最近邻缩放
        public bool OnlyWhenFullscreen = false; // 仅当前台窗口全屏时显示

        public bool HasCustomImage
        {
            get { return File.Exists(ImagePath); }
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(AppDir)) Directory.CreateDirectory(AppDir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# CrosshairWidget UWP 配置");
                sb.AppendLine("source=" + (Source == CrosshairSource.Generated ? "gen" : "img"));
                sb.AppendLine("size=" + TargetSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("opacity=" + Opacity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("offsetx=" + OffsetX.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("offsety=" + OffsetY.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pixelsharp=" + (PixelSharp ? "1" : "0"));
                sb.AppendLine("onlyfullscreen=" + (OnlyWhenFullscreen ? "1" : "0"));

                CrosshairStyle st = Style;
                sb.AppendLine("slen=" + st.Length.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sthick=" + st.Thickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sgap=" + st.Gap.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sangle=" + st.Angle.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("smain=" + ColorToString(st.MainColor));
                sb.AppendLine("souter=" + (st.OutlineEnabled ? "1" : "0"));
                sb.AppendLine("soutert=" + st.OutlineThickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("souterc=" + ColorToString(st.OutlineColor));
                sb.AppendLine("sinner=" + (st.InnerEnabled ? "1" : "0"));
                sb.AppendLine("sinnert=" + st.InnerThickness.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sinnerc=" + ColorToString(st.InnerColor));
                sb.AppendLine("sdot=" + (st.DotEnabled ? "1" : "0"));
                sb.AppendLine("sdotsz=" + st.DotSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sdotc=" + ColorToString(st.DotColor));
                sb.AppendLine("stshape=" + (st.HideTopArm ? "1" : "0"));
                sb.AppendLine("sarms=" + st.Arms.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sshape=" + st.CenterShape.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sarmop=" + st.ArmOpacity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sdotop=" + st.DotOpacity.ToString(CultureInfo.InvariantCulture));

                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // 配置保存失败不影响当前准星显示。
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
                        case "size": s.TargetSize = ClampInt(val, s.TargetSize, 8, 512); break;
                        case "opacity": s.Opacity = ClampInt(val, s.Opacity, 0, 100); break;
                        case "offsetx": s.OffsetX = ClampInt(val, s.OffsetX, -1000, 1000); break;
                        case "offsety": s.OffsetY = ClampInt(val, s.OffsetY, -1000, 1000); break;
                        case "pixelsharp": s.PixelSharp = val == "1"; break;
                        case "onlyfullscreen": s.OnlyWhenFullscreen = val == "1"; break;
                        case "source":
                            s.Source = val == "gen" ? CrosshairSource.Generated : CrosshairSource.Image;
                            hasSourceKey = true;
                            break;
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

            if (!hasSourceKey && File.Exists(ImagePath))
                s.Source = CrosshairSource.Image;

            // 图片文件丢失时回到设计器准星，避免只显示一片空白。
            if (s.Source == CrosshairSource.Image && !File.Exists(ImagePath))
                s.Source = CrosshairSource.Generated;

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
                return Color.FromArgb((byte)a, (byte)r, (byte)g, (byte)b);
            }
            catch
            {
                return fallback;
            }
        }
    }
}
