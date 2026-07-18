using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;

namespace Dorso.Services
{
    public class ScreenLockObserver : IDisposable
    {
        private DispatcherTimer? _checkTimer;
        private bool _isObserving = false;
        private bool _wasLocked = false;

        public event EventHandler? ScreenLocked;
        public event EventHandler? ScreenUnlocked;

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        public ScreenLockObserver()
        {
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void StartObserving()
        {
            if (_isObserving) return;

            _isObserving = true;
            _wasLocked = IsSessionLocked();

            _checkTimer = new DispatcherTimer();
            _checkTimer.Interval = TimeSpan.FromSeconds(1);
            _checkTimer.Tick += CheckTimer_Tick;
            _checkTimer.Start();

            Logger.LogInformation("Screen lock observer started");
        }

        public void StopObserving()
        {
            if (!_isObserving) return;

            _isObserving = false;
            _checkTimer?.Stop();
            _checkTimer = null;

            Logger.LogInformation("Screen lock observer stopped");
        }

        private void CheckTimer_Tick(object? sender, EventArgs e)
        {
            var isLocked = IsSessionLocked();

            if (isLocked && !_wasLocked)
            {
                Logger.LogDebug("Screen locked detected");
                ScreenLocked?.Invoke(this, EventArgs.Empty);
            }
            else if (!isLocked && _wasLocked)
            {
                Logger.LogDebug("Screen unlocked detected");
                ScreenUnlocked?.Invoke(this, EventArgs.Empty);
            }

            _wasLocked = isLocked;
        }

        private bool IsSessionLocked()
        {
            try
            {
                // Check if screen saver is running or session is locked
                var info = new LASTINPUTINFO();
                info.cbSize = (uint)Marshal.SizeOf(info);

                if (GetLastInputInfo(ref info))
                {
                    var idleTime = Environment.TickCount - info.dwTime;
                    var idleMinutes = TimeSpan.FromMilliseconds(idleTime).TotalMinutes;

                    // Consider screen "locked" after 5 minutes of inactivity
                    // This is a simplified check - real implementation could use WTS API
                    return idleMinutes > 5;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error checking screen lock status");
            }

            return false;
        }

        public void Dispose()
        {
            StopObserving();
        }
    }
}
