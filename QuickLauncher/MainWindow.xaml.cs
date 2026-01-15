using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace QuickLauncher
{
    public partial class MainWindow : System.Windows.Window
    {
        private LauncherConfig _cfg;
        private HotKeyManager? _hotkey;
        private Forms.NotifyIcon? _tray;
        private int _dragSourceIndex = -1;
        private System.Windows.Point _startPoint;

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        public MainWindow()
        {
            InitializeComponent();
            _cfg = ConfigService.Load();

            // 初期設定の反映
            this.Topmost = true;
            this.Opacity = _cfg.Opacity;
            menuAlwaysOnTop.IsChecked = true;
            menuShowOnStartup.IsChecked = _cfg.ShowOnLaunch;

            SourceInitialized += (s, e) => {
                try { _hotkey = new HotKeyManager(this, 0x0002, 0x20, ToggleVisibility); } catch { }
            };

            Loaded += (s, e) => {
                if (_cfg.PosX != -1) { Left = _cfg.PosX; Top = _cfg.PosY; }
                SetupButtons();
                RefreshButtons();
                SetupTray();
                if (!_cfg.ShowOnLaunch) Hide();
            };

            Closing += (s, e) => {
                _cfg.PosX = Left; _cfg.PosY = Top;
                ConfigService.Save(_cfg);
                _tray?.Dispose();
            };
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        // --- 背景メニュー（アプリ設定） ---

        private void OnToggleAlwaysOnTop(object sender, RoutedEventArgs e) => this.Topmost = menuAlwaysOnTop.IsChecked;
        private void OnToggleShowOnStartup(object sender, RoutedEventArgs e) { _cfg.ShowOnLaunch = menuShowOnStartup.IsChecked; ConfigService.Save(_cfg); }

        private void OnOpenConfigFolder(object sender, RoutedEventArgs e)
        {
            // 設定ファイルを選択した状態でエクスプローラーを開く
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }

        private void OnSetOpacity(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && double.TryParse(item.Tag?.ToString(), out double val))
            {
                this.Opacity = val;
                _cfg.Opacity = val;
                ConfigService.Save(_cfg);
            }
        }

        private void OnResetPosition(object sender, RoutedEventArgs e)
        {
            this.Left = 100; this.Top = 100;
            _cfg.PosX = 100; _cfg.PosY = 100;
        }

        private void OnExitMenuClick(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

        // --- ボタン関連の処理 ---

        private void SetupButtons()
        {
            ButtonGrid.Children.Clear();
            for (int i = 0; i < 10; i++)
            {
                var btn = new Button { Tag = i, Margin = new Thickness(8), AllowDrop = true };
                btn.Click += OnLaunch;
                btn.PreviewMouseDown += (s, e) => { _startPoint = e.GetPosition(null); };
                btn.PreviewMouseMove += OnBtnMouseMove;
                btn.DragEnter += (s, e) => { ((Button)s).Background = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)); };
                btn.DragLeave += (s, e) => { ((Button)s).ClearValue(Button.BackgroundProperty); };
                btn.Drop += (s, e) => { ((Button)s).ClearValue(Button.BackgroundProperty); OnDrop(s, e); };
                ButtonGrid.Children.Add(btn);
            }
        }

        private void RefreshButtons()
        {
            foreach (Button btn in ButtonGrid.Children)
            {
                int idx = (int)btn.Tag;
                string path = _cfg.Paths[idx];
                string customName = _cfg.Names[idx];
                btn.ClearValue(Button.BackgroundProperty);

                if (string.IsNullOrEmpty(path))
                {
                    btn.Content = "（空き）"; btn.ToolTip = null; btn.ContextMenu = null;
                    continue;
                }

                btn.ToolTip = path;

                // --- 右クリックメニューの構築 ---
                var menu = new ContextMenu();

                var miOpenFolder = new MenuItem { Header = "ファイルの場所を開く" };
                miOpenFolder.Click += (s, e) => {
                    try { Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { }
                };

                var miCopyPath = new MenuItem { Header = "パスをコピー" };
                miCopyPath.Click += (s, e) => { Clipboard.SetText(path); };

                var miRename = new MenuItem { Header = "ボタンの名前を変更" };
                miRename.Click += (s, e) => {
                    string newName = Microsoft.VisualBasic.Interaction.InputBox("表示名を入力してください", "名前の変更", customName ?? Path.GetFileName(path));
                    _cfg.Names[idx] = newName;
                    RefreshButtons();
                    ConfigService.Save(_cfg);
                };

                var miRemove = new MenuItem { Header = "この登録を解除" };
                miRemove.Click += (s, e) => { _cfg.Paths[idx] = ""; _cfg.Names[idx] = ""; RefreshButtons(); };

                menu.Items.Add(miOpenFolder);
                menu.Items.Add(miCopyPath);
                menu.Items.Add(miRename);
                menu.Items.Add(new Separator());
                menu.Items.Add(miRemove);
                btn.ContextMenu = menu;

                // --- 表示内容の構築 ---
                var stack = new StackPanel { Orientation = Orientation.Horizontal };
                var img = new Image { Width = 24, Height = 24, Margin = new Thickness(5) };
                var txt = new TextBlock
                {
                    Text = !string.IsNullOrEmpty(customName) ? customName : Path.GetFileName(path),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 32,
                    Width = 120
                };

                if (path.StartsWith("http"))
                {
                    if (string.IsNullOrEmpty(customName)) txt.Text = "Web: " + path.Split('/')[2];
                }
                else
                {
                    try
                    {
                        using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                            if (icon != null) using (var bmp = icon.ToBitmap())
                                {
                                    var hBmp = bmp.GetHbitmap();
                                    try { img.Source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
                                    finally { DeleteObject(hBmp); }
                                }
                    }
                    catch { }
                }

                stack.Children.Add(img); stack.Children.Add(txt);
                btn.Content = stack;
            }
        }

        private void OnLaunch(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;
            string path = _cfg.Paths[(int)btn.Tag];
            if (!string.IsNullOrEmpty(path)) LaunchPath(path, false);
        }

        private void LaunchPath(string path, bool asAdmin)
        {
            try
            {
                var psi = new ProcessStartInfo { UseShellExecute = true };

                // ★.ps1ならPowerShellで実行
                if (path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
                {
                    psi.FileName = "powershell.exe";
                    psi.Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{path}\"";
                }
                else
                {
                    psi.FileName = path;
                }

                if (asAdmin) psi.Verb = "runas";
                Process.Start(psi);
                Hide();
            }
            catch (Exception ex) { System.Windows.MessageBox.Show($"失敗: {ex.Message}"); }
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            var btn = (Button)sender;
            int targetIdx = (int)btn.Tag;
            if (_dragSourceIndex != -1 && _dragSourceIndex != targetIdx)
            {
                string p = _cfg.Paths[targetIdx]; string n = _cfg.Names[targetIdx];
                _cfg.Paths[targetIdx] = _cfg.Paths[_dragSourceIndex]; _cfg.Names[targetIdx] = _cfg.Names[_dragSourceIndex];
                _cfg.Paths[_dragSourceIndex] = p; _cfg.Names[_dragSourceIndex] = n;
                _dragSourceIndex = -1;
            }
            else
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files?.Length > 0) { _cfg.Paths[targetIdx] = files[0]; _cfg.Names[targetIdx] = ""; }
                }
                else if (e.Data.GetDataPresent(DataFormats.Text))
                {
                    string url = (string)e.Data.GetData(DataFormats.Text);
                    if (url.StartsWith("http")) { _cfg.Paths[targetIdx] = url; _cfg.Names[targetIdx] = ""; }
                }
            }
            RefreshButtons();
        }

        private void OnBtnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var btn = (Button)sender;
                System.Windows.Vector diff = _startPoint - e.GetPosition(null);
                if (Math.Abs(diff.X) > 5 || Math.Abs(diff.Y) > 5)
                {
                    _dragSourceIndex = (int)btn.Tag;
                    DragDrop.DoDragDrop(btn, btn, DragDropEffects.Move);
                }
            }
        }

        private void SetupTray()
        {
            _tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Visible = true, Text = "QuickLauncher" };
            _tray.Click += (s, e) => ToggleVisibility();
        }
        private void ToggleVisibility() { if (IsVisible) Hide(); else { Show(); Activate(); } }
    }
}