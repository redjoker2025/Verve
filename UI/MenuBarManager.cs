using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Dorso.Core;
using Microsoft.Extensions.Logging;

namespace Dorso.UI
{
    public class MenuBarManager : IDisposable
    {
        private readonly MainWindow _mainWindow;
        private IntPtr _notifyIconHandle = IntPtr.Zero;
        private IntPtr _windowHandle = IntPtr.Zero;
        private HwndSource? _hwndSource;
        private ContextMenu? _contextMenu;

        // Windows Shell API for NotifyIcon
        [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Shell_NotifyIcon(uint message, [In, Out] ref NOTIFYICONDATA pnid);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public uint uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public int Timeout;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_LBUTTONDBLCLK = 0x0203;

        public event EventHandler? OnToggleEnabled;
        public event EventHandler? OnRecalibrate;
        public event EventHandler? OnShowAnalytics;
        public event EventHandler? OnOpenSettings;
        public event EventHandler? OnOpenSupport;
        public event EventHandler? OnQuit;

        public MenuBarManager(MainWindow mainWindow)
        {
            _mainWindow = mainWindow;
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void Setup()
        {
            CreateHiddenWindow();
            CreateContextMenu();
            AddNotifyIcon();

            Logger.LogDebug("System tray icon created (pure WPF + Win32 API)");
        }

        private void CreateHiddenWindow()
        {
            var parameters = new HwndSourceParameters("DorsoTrayWindow")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ParentWindow = IntPtr.Zero
            };

            _hwndSource = new HwndSource(parameters);
            _hwndSource.AddHook(WndProc);
            _windowHandle = _hwndSource.Handle;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch ((uint)lParam)
            {
                case WM_RBUTTONDOWN:
                    ShowContextMenu();
                    handled = true;
                    break;
                case WM_LBUTTONDBLCLK:
                    OnToggleEnabled?.Invoke(this, EventArgs.Empty);
                    handled = true;
                    break;
            }

            return IntPtr.Zero;
        }

        private void CreateContextMenu()
        {
            _contextMenu = new ContextMenu();
            
            // 状态项
            var statusItem = new MenuItem { Header = "Starting...", IsEnabled = false };
            statusItem.Name = "StatusItem";
            _contextMenu.Items.Add(statusItem);

            _contextMenu.Items.Add(new Separator());

            // 启用/禁用项
            var enabledItem = new MenuItem
            {
                Header = "Enable",
                IsCheckable = true,
                IsChecked = true,
                InputGestureText = "Ctrl+Shift+D"
            };
            enabledItem.Click += (s, e) => OnToggleEnabled?.Invoke(s, e);
            enabledItem.Name = "EnabledItem";
            _contextMenu.Items.Add(enabledItem);

            // 重新校准项
            var recalibrateItem = new MenuItem
            {
                Header = "Recalibrate",
                InputGestureText = "R"
            };
            recalibrateItem.Click += (s, e) => OnRecalibrate?.Invoke(s, e);
            recalibrateItem.Name = "RecalibrateItem";
            _contextMenu.Items.Add(recalibrateItem);

            _contextMenu.Items.Add(new Separator());

            // 支持项
            var supportItem = new MenuItem { Header = "Support ❤️" };
            supportItem.Click += (s, e) => OnOpenSupport?.Invoke(s, e);
            _contextMenu.Items.Add(supportItem);

            // 分析项
            var analyticsItem = new MenuItem
            {
                Header = "Analytics",
                InputGestureText = "A"
            };
            analyticsItem.Click += (s, e) => OnShowAnalytics?.Invoke(s, e);
            _contextMenu.Items.Add(analyticsItem);

            // 设置项
            var settingsItem = new MenuItem
            {
                Header = "Settings",
                InputGestureText = ","
            };
            settingsItem.Click += (s, e) => OnOpenSettings?.Invoke(s, e);
            _contextMenu.Items.Add(settingsItem);

            _contextMenu.Items.Add(new Separator());

            // 退出项
            var quitItem = new MenuItem
            {
                Header = "Quit",
                InputGestureText = "Q"
            };
            quitItem.Click += (s, e) => OnQuit?.Invoke(s, e);
            _contextMenu.Items.Add(quitItem);
        }

        private void ShowContextMenu()
        {
            if (_contextMenu == null || _mainWindow == null) return;

            SetForegroundWindow(_windowHandle);
            
            _contextMenu.IsOpen = true;
        }

        private void AddNotifyIcon()
        {
            var iconData = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)),
                hWnd = _windowHandle,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_MOUSEMOVE,
                hIcon = GetApplicationIcon(),
                szTip = "Dorso - Posture Monitor"
            };

            if (!Shell_NotifyIcon(NIM_ADD, ref iconData))
            {
                Logger.LogWarning("Failed to create notify icon");
            }
        }

        private IntPtr GetApplicationIcon()
        {
            try
            {
                // 优先尝试从当前进程可执行文件提取图标
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                var module = process.MainModule;
                if (module != null && !string.IsNullOrEmpty(module.FileName))
                {
                    var hIcon = ExtractIcon(IntPtr.Zero, module.FileName, 0);
                    if (hIcon != IntPtr.Zero && hIcon != (IntPtr)1 && hIcon != (IntPtr)2)
                    {
                        return hIcon;
                    }
                }
            }
            catch
            {
                Logger.LogWarning("Failed to extract application icon");
            }

            // 回退：使用系统默认应用图标
            try
            {
                var hDefaultIcon = LoadIcon(IntPtr.Zero, IDI_APPLICATION);
                if (hDefaultIcon != IntPtr.Zero)
                {
                    return hDefaultIcon;
                }
            }
            catch
            {
                Logger.LogWarning("Failed to load default application icon");
            }

            return IntPtr.Zero;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr ExtractIcon(IntPtr hInst, string lpszFile, int nIconIndex);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr LoadIcon(IntPtr hInstance, int lpIconName);

        private const int IDI_APPLICATION = 32512;

        private void RemoveNotifyIcon()
        {
            var iconData = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)),
                hWnd = _windowHandle,
                uID = 1
            };

            Shell_NotifyIcon(NIM_DELETE, ref iconData);
        }

        public void UpdateStatus(string text, MenuBarIcon icon)
        {
            if (_contextMenu == null) return;

            var statusItem = FindMenuItem("StatusItem");
            if (statusItem != null)
            {
                statusItem.Header = text;
            }

            Logger.LogDebug("Status updated: {Status}", text);
        }

        public void UpdateEnabledState(bool enabled)
        {
            var enabledItem = FindMenuItem("EnabledItem");
            if (enabledItem != null)
            {
                enabledItem.IsChecked = enabled;
                enabledItem.Header = enabled ? "Disable" : "Enable";
            }
        }

        public void UpdateRecalibrateEnabled(bool enabled)
        {
            var recalibrateItem = FindMenuItem("RecalibrateItem");
            if (recalibrateItem != null)
            {
                recalibrateItem.IsEnabled = enabled;
            }
        }

        private MenuItem? FindMenuItem(string name)
        {
            if (_contextMenu == null) return null;

            foreach (var item in _contextMenu.Items)
            {
                if (item is MenuItem menuItem && menuItem.Name == name)
                {
                    return menuItem;
                }
            }
            return null;
        }

        public void Cleanup()
        {
            try
            {
                RemoveNotifyIcon();
                
                _hwndSource?.RemoveHook(WndProc);
                _hwndSource?.Dispose();
                _hwndSource = null;
                
                Logger.LogDebug("MenuBar resources cleaned up");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error cleaning up MenuBar");
            }
        }

        public void Dispose()
        {
            Cleanup();
        }
    }
}
