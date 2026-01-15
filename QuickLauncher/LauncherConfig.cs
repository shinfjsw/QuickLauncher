using System.Collections.Generic;

namespace QuickLauncher
{
    public class LauncherConfig
    {
        public string[] Paths { get; set; } = new string[10];
        public string[] Names { get; set; } = new string[10]; // 追加：表示名
        public bool ShowOnLaunch { get; set; } = true;
        public double PosX { get; set; } = -1;
        public double PosY { get; set; } = -1;
        public double Opacity { get; set; } = 1.0; // 追加：透明度
    }
}