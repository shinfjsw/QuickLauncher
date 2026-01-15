using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuickLauncher
{
    public class HotKeyManager : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int WM_HOTKEY = 0x0312;
        private readonly int _id;
        private readonly IntPtr _handle;
        private HwndSource? _hwndSource;
        private readonly Action _action;

        public HotKeyManager(System.Windows.Window window, uint modifiers, uint vk, Action action)
        {
            _handle = new WindowInteropHelper(window).Handle;
            _id = GetHashCode();
            _action = action;

            if (!RegisterHotKey(_handle, _id, modifiers, vk))
                System.Windows.MessageBox.Show("ホットキーの登録に失敗しました。");

            _hwndSource = HwndSource.FromHwnd(_handle);
            _hwndSource.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == _id)
            {
                _action();
                handled = true;
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            _hwndSource?.RemoveHook(WndProc);
            _hwndSource = null;
            UnregisterHotKey(_handle, _id);
        }
    }
}