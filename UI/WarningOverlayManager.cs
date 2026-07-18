using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Dorso.Core;

namespace Dorso.UI
{
    public class WarningOverlayManager : IDisposable
    {
        private Window? _overlayWindow;
        private RadialGradientBrush _warningBrush = null!;
        private double _currentIntensity = 0;
        private double _targetIntensity = 0;
        private bool _isVisible = false;
        private DispatcherTimer? _animationTimer;
        private System.Windows.Media.Color _warningColor = System.Windows.Media.Color.FromArgb(255, 244, 67, 54); // 红色

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, int affinity);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        // SetWindowPos 标志
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const uint SWP_NOSENDCHANGING = 0x0100;

        private const int SW_SHOWNOACTIVATE = 4;
        private const int WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        // GetWindowLong / SetWindowLong
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TRANSPARENT = 0x00000020;  // 点击穿透
        private const int WS_EX_LAYERED = 0x00080000;

        public WarningOverlayManager()
        {
        }

        public WarningOverlayManager(Window ownerWindow)
        {
            // 兼容旧调用方式
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void Show(double intensity)
        {
            _targetIntensity = Math.Clamp(intensity, 0, 1);
            _isVisible = true;
            EnsureOverlayWindow();
            StartAnimation();

            Logger.LogInformation("Showing warning overlay with intensity {Intensity}", intensity);
        }

        public void Hide()
        {
            _targetIntensity = 0;
            _isVisible = false;
            StartAnimation();

            Logger.LogInformation("Hiding warning overlay");
        }

        public void SetWarningColor(System.Windows.Media.Color color)
        {
            _warningColor = color;
            UpdateBrush();
        }

        private void EnsureOverlayWindow()
        {
            if (_overlayWindow != null)
            {
                ApplyTopMostToWindow(_overlayWindow);
                return;
            }

            _overlayWindow = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                Left = 0,
                Top = 0,
                Width = SystemParameters.PrimaryScreenWidth,
                Height = SystemParameters.PrimaryScreenHeight,
                Opacity = 0,
                Focusable = false,
                ShowActivated = false
            };

            _overlayWindow.SourceInitialized += (s, e) =>
            {
                ApplyTopMostToWindow(_overlayWindow);
                try
                {
                    var helper = new WindowInteropHelper(_overlayWindow);
                    SetWindowDisplayAffinity(helper.Handle, WDA_EXCLUDEFROMCAPTURE);
                }
                catch
                {
                    // 旧版本 Windows 不支持
                }
            };

            UpdateBrush();
            _overlayWindow.Content = new Border
            {
                Background = _warningBrush
            };

            _overlayWindow.Show();
            ApplyTopMostToWindow(_overlayWindow);
        }

        private void UpdateBrush()
        {
            _warningBrush = new RadialGradientBrush
            {
                GradientOrigin = new System.Windows.Point(0.5, 0.4),
                Center = new System.Windows.Point(0.5, 0.4),
                RadiusX = 0.7,
                RadiusY = 0.7
            };

            // 调整透明度：让红屏清晰可见但不影响使用
            // 最大强度时约 55% 不透明度，中段约 35%
            var maxAlpha = (byte)(140 * _currentIntensity);
            var midAlpha = (byte)(85 * _currentIntensity);
            var edgeAlpha = (byte)(40 * _currentIntensity);

            _warningBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.0));
            _warningBrush.GradientStops.Add(new GradientStop(
                System.Windows.Media.Color.FromArgb(edgeAlpha, _warningColor.R, _warningColor.G, _warningColor.B), 0.3));
            _warningBrush.GradientStops.Add(new GradientStop(
                System.Windows.Media.Color.FromArgb(midAlpha, _warningColor.R, _warningColor.G, _warningColor.B), 0.6));
            _warningBrush.GradientStops.Add(new GradientStop(
                System.Windows.Media.Color.FromArgb(maxAlpha, _warningColor.R, _warningColor.G, _warningColor.B), 1.0));

            if (_overlayWindow != null && _overlayWindow.Content is Border border)
            {
                border.Background = _warningBrush;
            }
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

                // 4. 再次强制置顶
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to apply topmost to warning window");
            }
        }

        private void StartAnimation()
        {
            if (_animationTimer == null)
            {
                _animationTimer = new DispatcherTimer();
                _animationTimer.Interval = TimeSpan.FromMilliseconds(33);
                _animationTimer.Tick += AnimationTick;
            }
            _animationTimer.Start();
        }

        private void AnimationTick(object? sender, EventArgs e)
        {
            var diff = _targetIntensity - _currentIntensity;

            if (Math.Abs(diff) < 0.01)
            {
                _currentIntensity = _targetIntensity;
                _animationTimer?.Stop();

                if (_targetIntensity == 0 && _overlayWindow != null)
                {
                    _overlayWindow.Hide();
                }
                return;
            }

            _currentIntensity += diff * 0.2; // 平滑动画
            UpdateBrush();

            if (_overlayWindow != null)
            {
                _overlayWindow.Opacity = 1;
                if (!_overlayWindow.IsVisible && _isVisible)
                {
                    _overlayWindow.Show();
                    ApplyTopMostToWindow(_overlayWindow);
                }
            }
        }

        public void Dispose()
        {
            _animationTimer?.Stop();
            _animationTimer = null;
            _overlayWindow?.Close();
            _overlayWindow = null;
        }

        public void Cleanup()
        {
            Dispose();
        }
    }
}
