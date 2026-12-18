using System;
using Windows.UI;

namespace CrosshairSpikeUwp
{
    /// <summary>参数化准星的完整参数模型，数值和含义沿用 Win32 版。</summary>
    public class CrosshairStyle
    {
        // 主体
        public int Length = 12;
        public int Thickness = 2;
        public int Gap = 4;
        public int Angle = 0;
        public Color MainColor = Color.FromArgb(255, 60, 255, 140);

        // 外描边（最外圈）
        public bool OutlineEnabled = true;
        public int OutlineThickness = 1;
        public Color OutlineColor = Color.FromArgb(210, 0, 0, 0);

        // 次描边（夹在主体与外描边之间）
        public bool InnerEnabled = false;
        public int InnerThickness = 1;
        public Color InnerColor = Color.FromArgb(255, 20, 70, 45);

        // 中心点
        public bool DotEnabled = false;
        public int DotSize = 2;
        public Color DotColor;

        // 不透明度（0-100）
        public int ArmOpacity = 100;
        public int DotOpacity = 100;

        // 形状
        public int Arms = 4;
        public bool HideTopArm = false;
        public int CenterShape = 0; // 0=方块 1=圆 2=爱心 3=三角 4=菱形 5=五角星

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

    /// <summary>12 个内置预设，沿用 Win32 版的参数。</summary>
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

            // 未单独设置点颜色的预设跟随主体色，避免默认点使用旧的初始化颜色。
            s.DotColor = s.MainColor;
            return s;
        }
    }
}
