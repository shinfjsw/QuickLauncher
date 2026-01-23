using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace QuickLauncher
{
    /// <summary>
    /// QuickLauncher
    /// Version: v1.1.1
    /// 
    /// [バージョン管理ルール]
    /// v1.x.y
    /// x: 機能追加（ボタン追加、新しいドラッグ＆ドロップ対応など）
    /// y: 細かい修正（バグ修正、URL判定の厳格化など）
    /// 
    /// [更新履歴]（３つくらいまでは残しておく）
    /// v1.1.1: 2026/01/19 - ChatGPTのレビューに基づき、URL判定の厳格化とコードの安全性向上
    /// v1.1.0: 2026/01/18 - ブラウザからのURLドラッグ＆ドロップ、短縮URL補完機能を追加
    /// v1.0.1: 2026/01/17 - ウィンドウ中央リセット、透明度チェック機能のバグ修正
    /// 

    public partial class MainWindow : System.Windows.Window
    {
        private LauncherConfig _cfg;
        private HotKeyManager? _hotkey;
        private System.Windows.Forms.NotifyIcon? _tray;
        private int _dragSourceIndex = -1;
        private System.Windows.Point _startPoint;

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        public MainWindow()
        {
            InitializeComponent();
            this.Title = "QuickLauncher v1.1.1"; // ここにバージョンを書いておく
            _cfg = ConfigService.Load();

            this.Topmost = _cfg.AlwaysOnTop;
            this.Opacity = _cfg.Opacity;

            SourceInitialized += (s, e) => {
                try { _hotkey = new HotKeyManager(this, 0x0002, 0x20, ToggleVisibility); } catch { }
            };

            Loaded += (s, e) => {
                if (_cfg.PosX != -1) { Left = _cfg.PosX; Top = _cfg.PosY; }

                menuAlwaysOnTop.IsChecked = _cfg.AlwaysOnTop;
                menuDontHide.IsChecked = _cfg.DontHideAfterLaunch;
                menuShowOnStartup.IsChecked = _cfg.ShowOnLaunch;

                SetupButtons();
                RefreshButtons();
                SetupTray();

                // 透明度のメニューに現在の設定を反映
                foreach (System.Windows.Controls.MenuItem mi in menuOpacity.Items)
                {
                    if (double.TryParse(mi.Tag?.ToString(), out double v))
                        mi.IsChecked = (Math.Abs(v - _cfg.Opacity) < 0.01);
                }

                if (!_cfg.ShowOnLaunch) Hide();
            };

            Closing += (s, e) => {
                _cfg.PosX = Left; _cfg.PosY = Top;
                ConfigService.Save(_cfg);
                _tray?.Dispose();
            };
        }

        private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove();
        }

        private void OnToggleAlwaysOnTop(object sender, RoutedEventArgs e)
        {
            _cfg.AlwaysOnTop = menuAlwaysOnTop.IsChecked;
            this.Topmost = _cfg.AlwaysOnTop;
            ConfigService.Save(_cfg);
        }
        private void OnToggleDontHide(object sender, RoutedEventArgs e)
        {
            _cfg.DontHideAfterLaunch = menuDontHide.IsChecked;
            ConfigService.Save(_cfg);
        }
        private void OnToggleShowOnStartup(object sender, RoutedEventArgs e)
        {
            _cfg.ShowOnLaunch = menuShowOnStartup.IsChecked;
            ConfigService.Save(_cfg);
        }
        private void OnOpenConfigFolder(object sender, RoutedEventArgs e)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        private void OnSetOpacity(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.MenuItem item && double.TryParse(item.Tag?.ToString(), out double val))
            {
                this.Opacity = val;
                _cfg.Opacity = val;
                ConfigService.Save(_cfg);

                // 他のチェックを外して、クリックしたものだけにチェックを入れる
                foreach (System.Windows.Controls.MenuItem mi in menuOpacity.Items)
                {
                    mi.IsChecked = (mi == item);
                }
            }
        }
        private void OnResetPosition(object sender, RoutedEventArgs e)
        {
            // 1. 画面の作業領域（タスクバーなどを除いた広さ）を取得
            double screenWidth = SystemParameters.WorkArea.Width;
            double screenHeight = SystemParameters.WorkArea.Height;

            // 2. 中央位置を計算 ( (画面幅 - アプリ幅) / 2 )
            this.Left = (screenWidth - this.ActualWidth) / 2;
            this.Top = (screenHeight - this.ActualHeight) / 2;

            // 3. 設定ファイルにも保存
            _cfg.PosX = this.Left;
            _cfg.PosY = this.Top;
            ConfigService.Save(_cfg);
        }
        private void OnLinkToStartup(object sender, RoutedEventArgs e)
        {
            try
            {
                // 自分の実行ファイルのパスを取得
                string exePath = Environment.ProcessPath!;
                // スタートアップフォルダのパス
                string startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "QuickLauncher.lnk");

                // PowerShellコマンド（WScript.Shellを使ってショートカット作成）
                string psCommand = $"$s=(New-Object -COM WScript.Shell).CreateShortcut('{startupPath}');$s.TargetPath='{exePath}';$s.Save()";

                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{psCommand}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                System.Windows.MessageBox.Show("スタートアップフォルダにショートカットを作成しました。");
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"ショートカット作成に失敗しました: {ex.Message}");
            }
        }
        private void OnExitMenuClick(object sender, RoutedEventArgs e) => System.Windows.Application.Current.Shutdown();

        private void SetupButtons()
        {
            ButtonGrid.Children.Clear();
            for (int i = 0; i < 10; i++)
            {
                var btn = new System.Windows.Controls.Button { Tag = i, Margin = new Thickness(8), AllowDrop = true };
                btn.Click += OnLaunch;
                btn.PreviewMouseDown += (s, e) => { _startPoint = e.GetPosition(null); };
                btn.PreviewMouseMove += OnBtnMouseMove;
                btn.DragEnter += (s, e) => { ((System.Windows.Controls.Button)s).Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x66, 0x66, 0x66)); };
                btn.DragLeave += (s, e) => { ((System.Windows.Controls.Button)s).ClearValue(System.Windows.Controls.Button.BackgroundProperty); };
                // 住所を明示してエラー回避
                btn.DragOver += (s, e) => { e.Effects = System.Windows.DragDropEffects.Copy | System.Windows.DragDropEffects.Move; e.Handled = true; };
                btn.Drop += (s, e) => { ((System.Windows.Controls.Button)s).ClearValue(System.Windows.Controls.Button.BackgroundProperty); OnDrop(s, e); };
                ButtonGrid.Children.Add(btn);
            }
        }

        private void RefreshButtons()
        {
            foreach (System.Windows.Controls.Button btn in ButtonGrid.Children)
            {
                int idx = (int)btn.Tag;
                string path = _cfg.Paths[idx];
                string customName = _cfg.Names[idx];
                btn.ClearValue(System.Windows.Controls.Button.BackgroundProperty);

                if (string.IsNullOrEmpty(path))
                {
                    btn.Content = "（空き）"; btn.ToolTip = null; btn.ContextMenu = null;
                    continue;
                }

                btn.ToolTip = path;
                var menu = new System.Windows.Controls.ContextMenu();
                var miOpenFolder = new System.Windows.Controls.MenuItem { Header = "ファイルの場所を開く" };
                miOpenFolder.Click += (s, e) => { try { Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { } };
                var miCopyPath = new System.Windows.Controls.MenuItem { Header = "パスをコピー" };
                miCopyPath.Click += (s, e) => { System.Windows.Clipboard.SetText(path); }; // Clipboardに住所を追加
                var miRename = new System.Windows.Controls.MenuItem { Header = "ボタンの名前を変更" };
                miRename.Click += (s, e) => {
                    string newName = Microsoft.VisualBasic.Interaction.InputBox("表示名を入力", "名前変更", customName ?? Path.GetFileName(path));
                    _cfg.Names[idx] = newName; RefreshButtons(); ConfigService.Save(_cfg);
                };
                var miRemove = new System.Windows.Controls.MenuItem { Header = "この登録を解除" };
                miRemove.Click += (s, e) => { _cfg.Paths[idx] = ""; _cfg.Names[idx] = ""; RefreshButtons(); ConfigService.Save(_cfg); };

                menu.Items.Add(miOpenFolder); menu.Items.Add(miCopyPath); menu.Items.Add(miRename);
                menu.Items.Add(new System.Windows.Controls.Separator()); menu.Items.Add(miRemove);
                btn.ContextMenu = menu;

                var stack = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
                var img = new System.Windows.Controls.Image { Width = 24, Height = 24, Margin = new Thickness(5) };
                var txt = new System.Windows.Controls.TextBlock { Text = !string.IsNullOrEmpty(customName) ? customName : Path.GetFileName(path), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxHeight = 32, Width = 120 };

                if (!path.StartsWith("http"))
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
            var btn = (System.Windows.Controls.Button)sender;
            string path = _cfg.Paths[(int)btn.Tag];
            if (!string.IsNullOrEmpty(path)) LaunchPath(path);
        }

        private void LaunchPath(string path)
        {
            try
            {
                var psi = new ProcessStartInfo { UseShellExecute = true };
                if (path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
                {
                    psi.FileName = "powershell.exe";
                    psi.Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{path}\"";
                }
                else { psi.FileName = path; }
                Process.Start(psi);
                if (!_cfg.DontHideAfterLaunch) Hide();
            }
            catch (Exception ex) { System.Windows.MessageBox.Show($"失敗: {ex.Message}"); }
        }

        private void OnDrop(object sender, System.Windows.DragEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button btn) return;
            int targetIdx = (int)btn.Tag;

            // --- パターンA: アプリ内のボタン入れ替え ---
            if (_dragSourceIndex != -1)
            {
                if (_dragSourceIndex != targetIdx)
                {
                    // 中身を入れ替える
                    string p = _cfg.Paths[targetIdx]; string n = _cfg.Names[targetIdx];
                    _cfg.Paths[targetIdx] = _cfg.Paths[_dragSourceIndex];
                    _cfg.Names[targetIdx] = _cfg.Names[_dragSourceIndex];
                    _cfg.Paths[_dragSourceIndex] = p;
                    _cfg.Names[_dragSourceIndex] = n;

                    RefreshButtons();
                    ConfigService.Save(_cfg);
                }
                return; // 入れ替えをした（あるいは自分自身に落とした）ので、ここで終了
            }

            // --- パターンB: 外部（ファイル・URL）からの新規登録 ---
            string newPath = "";
            string newName = "";

            // 1. ファイルドロップ判定
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                if (files?.Length > 0)
                {
                    newPath = files[0];
                    newName = "";
                }
            }

            // 2. テキスト・URL判定（ファイルじゃなかった場合のみ）
            if (string.IsNullOrEmpty(newPath))
            {
                string droppedText = "";
                // URL形式を優先
                if (e.Data.GetDataPresent("UniformResourceLocator"))
                {
                    try
                    {
                        var stream = e.Data.GetData("UniformResourceLocator") as System.IO.MemoryStream;
                        if (stream != null)
                        {
                            using (var reader = new System.IO.StreamReader(stream))
                            {
                                droppedText = reader.ReadToEnd().Trim('\0');
                            }
                        }
                    }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
                }
                // テキスト形式
                if (string.IsNullOrWhiteSpace(droppedText) && e.Data.GetDataPresent(System.Windows.DataFormats.Text))
                {
                    droppedText = e.Data.GetData(System.Windows.DataFormats.Text) as string ?? "";
                }

                if (!string.IsNullOrWhiteSpace(droppedText))
                {
                    droppedText = droppedText.Trim();
                    if (System.IO.File.Exists(droppedText) || System.IO.Directory.Exists(droppedText))
                    {
                        newPath = droppedText;
                    }
                    else
                    {
                        string tempUrl = droppedText;
                        if (!droppedText.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            tempUrl = "https://" + droppedText;
                        }
                        // URLとして妥当なら採用
                        if (Uri.TryCreate(tempUrl, UriKind.Absolute, out Uri? result) &&
                            (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps) &&
                            droppedText.Contains("."))
                        {
                            newPath = tempUrl;
                            newName = droppedText;
                        }
                    }
                }
            }

            // 登録実行
            if (!string.IsNullOrEmpty(newPath))
            {
                _cfg.Paths[targetIdx] = newPath;
                _cfg.Names[targetIdx] = newName;
                RefreshButtons();
                ConfigService.Save(_cfg);
            }
        }
        private void OnBtnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
            {
                if (sender is System.Windows.Controls.Button btn)
                {
                    System.Windows.Vector diff = _startPoint - e.GetPosition(null);
                    if (Math.Abs(diff.X) > 5 || Math.Abs(diff.Y) > 5)
                    {
                        // 1. 移動開始：どのボタンを掴んだか記録
                        _dragSourceIndex = (int)btn.Tag;

                        // 2. ドラッグ実行（ドロップが終わるまでここで止まる）
                        System.Windows.DragDrop.DoDragDrop(btn, btn, System.Windows.DragDropEffects.Move);

                        // 3. 重要：何が起きても、終わったら必ず「移動中」の記憶をリセット
                        _dragSourceIndex = -1;
                    }
                }
            }
        }

        private void SetupTray()
        {
            _tray = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Visible = true, Text = "QuickLauncher_Ctrl+Spaceで表示/非表示切替" };
            _tray.Click += (s, e) => ToggleVisibility();
        }
        private void ToggleVisibility() { if (IsVisible) Hide(); else { Show(); Activate(); } }
    }
}