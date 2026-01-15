using System;
using System.Threading;
using System.Windows;

namespace QuickLauncher
{
    public partial class App : System.Windows.Application
    {
        private static Mutex? _mutex = null;

        protected override void OnStartup(System.Windows.StartupEventArgs e)
        {
            const string appName = "QuickLauncher_Unique_Mutex_Name";

            // createdNew をここで直接受け取るように変更（IDE0018への対応）
            _mutex = new Mutex(true, appName, out bool createdNew);

            if (!createdNew)
            {
                System.Windows.MessageBox.Show("アプリが既に起動済みです。\n表示/非表示の切り替えはCtrl+Spaceで行ってください",
                                "確認", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            base.OnStartup(e);
        }
    }
}