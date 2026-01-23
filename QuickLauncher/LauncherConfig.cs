namespace QuickLauncher
{
    public class LauncherConfig
    {
        public string[] Paths { get; set; } = new string[10];
        public string[] Names { get; set; } = new string[10];
        public bool AlwaysOnTop { get; set; } = false;
        public bool DontHideAfterLaunch { get; set; } = false;
        public bool ShowOnLaunch { get; set; } = false;
        public double PosX { get; set; } = -1;
        public double PosY { get; set; } = -1;
        public double Opacity { get; set; } = 1.0;
    }
}