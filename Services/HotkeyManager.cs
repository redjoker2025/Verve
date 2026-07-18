using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using Dorso.Core;

namespace Dorso.Services
{
    public class HotkeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int MOD_CONTROL = 0x0002;
        private const int MOD_SHIFT = 0x0004;
        private const int MOD_ALT = 0x0001;
        private const int MOD_WIN = 0x0008;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private IntPtr _windowHandle = IntPtr.Zero;
        private HwndSource? _hwndSource;
        private int _hotKeyId = 9000;
        private bool _isRegistered = false;
        private bool _isEnabled = true;
        private KeyboardShortcut _shortcut = KeyboardShortcut.DefaultShortcut;

        public event EventHandler? OnHotkeyPressed;

        public HotkeyManager()
        {
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void Configure(bool isEnabled, KeyboardShortcut shortcut)
        {
            _isEnabled = isEnabled;
            _shortcut = shortcut;

            if (_isEnabled)
            {
                Register();
            }
            else
            {
                Unregister();
            }
        }

        private void EnsureHiddenWindow()
        {
            if (_hwndSource != null) return;

            var source = new HwndSourceParameters("DorsoHotkeyReceiver")
            {
                Width = 0,
                Height = 0,
                ParentWindow = IntPtr.Zero,
                WindowStyle = 0
            };

            _hwndSource = new HwndSource(source);
            _hwndSource.AddHook(WndProc);
            _windowHandle = _hwndSource.Handle;
        }

        private void Register()
        {
            Unregister();

            if (!_isEnabled) return;

            try
            {
                EnsureHiddenWindow();

                var modifiers = GetModifiers(_shortcut.Modifiers);
                var key = GetVirtualKeyCode(_shortcut.Key);

                if (RegisterHotKey(_windowHandle, _hotKeyId, modifiers, key))
                {
                    _isRegistered = true;
                    Logger.LogInformation("Global hotkey registered: {Modifiers}+{Key}", _shortcut.Modifiers, _shortcut.Key);
                }
                else
                {
                    Logger.LogWarning("Failed to register global hotkey (error: {Error})", Marshal.GetLastWin32Error());
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error registering hotkey");
            }
        }

        public void Unregister()
        {
            if (_isRegistered && _windowHandle != IntPtr.Zero)
            {
                UnregisterHotKey(_windowHandle, _hotKeyId);
                _isRegistered = false;
                Logger.LogDebug("Hotkey unregistered");
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                var hotKeyId = wParam.ToInt32();
                if (hotKeyId == _hotKeyId)
                {
                    Logger.LogDebug("Hotkey pressed");
                    try
                    {
                        System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            OnHotkeyPressed?.Invoke(this, EventArgs.Empty);
                        }));
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError(ex, "Error invoking hotkey handler");
                    }
                    handled = true;
                }
            }

            return IntPtr.Zero;
        }

        private uint GetModifiers(ModifierKeys modifiers)
        {
            uint result = 0;
            if (modifiers.HasFlag(ModifierKeys.Control)) result |= MOD_CONTROL;
            if (modifiers.HasFlag(ModifierKeys.Shift)) result |= MOD_SHIFT;
            if (modifiers.HasFlag(ModifierKeys.Alt)) result |= MOD_ALT;
            if (modifiers.HasFlag(ModifierKeys.Windows)) result |= MOD_WIN;
            return result;
        }

        private uint GetVirtualKeyCode(Key key)
        {
            var virtualKey = KeyInterop.VirtualKeyFromKey(key);
            return (uint)virtualKey;
        }

        public void Dispose()
        {
            Unregister();

            try
            {
                _hwndSource?.RemoveHook(WndProc);
                _hwndSource?.Dispose();
                _hwndSource = null;
            }
            catch
            {
                // 忽略
            }
        }
    }
}
