using IWshRuntimeLibrary;
using System;
using System.IO;

namespace QuickLauncher
{
    public static class StartupService
    {
        public static void Register()
        {
            string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            string shortcutPath = Path.Combine(startupDir, "QuickLauncher.lnk");
            string exePath = Environment.ProcessPath!;

            if (System.IO.File.Exists(shortcutPath))
            {
                var shell = new WshShell();
                var shortcut = (IWshShortcut)shell.CreateShortcut(shortcutPath);
                if (shortcut.TargetPath == exePath) return;
            }

            var res = System.Windows.MessageBox.Show("PC起動時に自動起動しますか？", "設定", System.Windows.MessageBoxButton.YesNo);
            if (res == System.Windows.MessageBoxResult.Yes)
            {
                var shell = new WshShell();
                var shortcut = (IWshShortcut)shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = exePath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcut.Save();
            }
        }
    }
}