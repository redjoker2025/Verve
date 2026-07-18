using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using Dorso.Core;

namespace Dorso.UI
{
    public class BlurOverlayManager : IDisposable
    {
        private readonly Window _ownerWindow;
        private List<Window> _overlayWindows = new List<Window>();
        private double _currentBlurRadius = 0;
        private double _targetBlurRadius = 0;
        private double _intensity = 1.0;
        private bool _isVisible = false;
        private System.Windows.Threading.DispatcherTimer? _animationTimer;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, int affinity);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_BLURBEHIND = 7;

        // SetWindowPos 标志
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const uint SWP_NOSENDCHANGING = 0x0100;

        // ShowWindow 命令
        private const int SW_SHOWNOACTIVATE = 4;
        private const int SW_SHOWNA = 8;

        // SetWindowDisplayAffinity
        private const int WDA_EXCLUDEFROMCAPTURE = 0x00000011;
        private const int WDA_NONE = 0x00000000;

        // GetWindowLong / SetWindowLong
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TRANSPARENT = 0x00000020;  // 点击穿透
        private const int WS_EX_LAYERED = 0x00080000;

        public BlurOverlayManager(Window ownerWindow)
        {
            _ownerWindow = ownerWindow;
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void Show()
        {
            if (_isVisible) return;

            _targetBlurRadius = 30 * _intensity;
            _isVisible = true;

            EnsureOverlayWindows();
            StartAnimation();

            Logger.LogInformation("Showing blur overlay");
        }

        public void Hide()
        {
            if (!_isVisible) return;

            _targetBlurRadius = 0;
            _isVisible = false;
            StartAnimation();

            Logger.LogInformation("Hiding blur overlay");
        }

        public void SetIntensity(double intensity)
        {
            _intensity = intensity;
            if (_isVisible)
            {
                _targetBlurRadius = 30 * _intensity;
                StartAnimation();
            }
        }

        private void EnsureOverlayWindows()
        {
            if (_overlayWindows.Count > 0)
            {
                foreach (var w in _overlayWindows)
                {
                    ApplyTopMostToWindow(w);
                }
                return;
            }

            // 使用主显示器（简化实现）
            var primaryScreen = System.Windows.SystemParameters.PrimaryScreenWidth;
            var primaryHeight = System.Windows.SystemParameters.PrimaryScreenHeight;

            CreateOverlayWindowForScreen(0, 0, primaryScreen, primaryHeight);
        }

        private void CreateOverlayWindowForScreen(double left, double top, double width, double height)
        {
            var overlayWindow = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                Left = left,
                Top = top,
                Width = width,
                Height = height,
                Opacity = 0.3 * _intensity,
                Focusable = false,
                ShowActivated = false
            };

            overlayWindow.SourceInitialized += (s, e) =>
            {
                EnableDwmBlur(overlayWindow);
                ApplyTopMostToWindow(overlayWindow);
            };

            // 不抢焦点的方式显示
            overlayWindow.Show();
            _overlayWindows.Add(overlayWindow);

            // 显示后立即再次置顶
            ApplyTopMostToWindow(overlayWindow);
        }

        /// <summary>
        /// 应用最强置顶：使用 Win32 API 让窗口位于所有窗口之上，但点击穿透确保用户能正常使用电脑
        /// </summary>
        private void ApplyTopMostToWindow(Window window)
        {
            try
            {
                var helper = new WindowInteropHelper(window);
                var hwnd = helper.Handle;
                if (hwnd == IntPtr.Zero) return;

                // 1. 设置扩展样式：工具窗口 + 不激活 + 点击穿透 + 分层
                var extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                extendedStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_LAYERED;
                SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle);

                // 2. 使用 SetWindowPos 强制置顶到最顶层
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING);

                // 3. 显示但不激活
                ShowWindow(hwnd, SW_SHOWNOACTIVATE);

                // 4. 再次强制置顶（确保覆盖所有窗口）
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to apply topmost to window");
            }
        }

        private void EnableDwmBlur(Window window)
        {
            try
            {
                var helper = new WindowInteropHelper(window);
                var hwnd = helper.Handle;

                // 启用模糊效果
                var margins = new MARGINS
                {
                    cxLeftWidth = -1,
                    cxRightWidth = -1,
                    cyTopHeight = -1,
                    cyBottomHeight = -1
                };

                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                // 启用暗色模式
                int useDarkMode = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));

                // 防止窗口被截图捕获（更强大的覆盖）
                try
                {
                    SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
                }
                catch
                {
                    // 旧版本 Windows 不支持，忽略
                }

                Logger.LogDebug("DWM blur enabled for window");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to enable DWM blur");
            }
        }

        private void StartAnimation()
        {
            if (_animationTimer == null)
            {
                _animationTimer = new System.Windows.Threading.DispatcherTimer();
                _animationTimer.Interval = TimeSpan.FromMilliseconds(33); // ~30 FPS
                _animationTimer.Tick += AnimationTick;
            }

            _animationTimer.Start();
        }

        private void AnimationTick(object? sender, EventArgs e)
        {
            var diff = _targetBlurRadius - _currentBlurRadius;

            if (Math.Abs(diff) < 0.5)
            {
                _currentBlurRadius = _targetBlurRadius;
                _animationTimer?.Stop();

                if (_targetBlurRadius == 0)
                {
                    HideOverlayWindows();
                }
                return;
            }

            _currentBlurRadius += diff * 0.15; // 平滑动画

            UpdateOverlayOpacity();
        }

        private void UpdateOverlayOpacity()
        {
            var opacity = Math.Max(0, Math.Min(1, (_currentBlurRadius / 30.0) * 0.3 * _intensity));

            foreach (var window in _overlayWindows)
            {
                window.Opacity = opacity;
            }
        }

        private void HideOverlayWindows()
        {
            foreach (var window in _overlayWindows)
            {
                window.Hide();
            }
        }

        public void RebuildOverlays()
        {
            Cleanup();
            if (_isVisible)
            {
                EnsureOverlayWindows();
                UpdateOverlayOpacity();
            }
        }

        public void Cleanup()
        {
            _animationTimer?.Stop();
            _animationTimer = null;

            foreach (var window in _overlayWindows)
            {
                try
                {
                    if (window.Dispatcher.CheckAccess())
                    {
                        window.Close();
                    }
                    else
                    {
                        window.Dispatcher.Invoke(() => window.Close());
                    }
                }
                catch
                {
                    // 忽略关闭错误
                }
            }
            _overlayWindows.Clear();
        }

        public void Dispose()
        {
            Cleanup();
        }
    }
}
