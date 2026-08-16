using System;
using Microsoft.Win32;
using Microsoft.Extensions.Logging;

namespace Dorso.Services
{
    public class ScreenLockObserver : IDisposable
    {
        private bool _isObserving = false;
        private bool _wasLocked = false;

        public event EventHandler? ScreenLocked;
        public event EventHandler? ScreenUnlocked;

        public ScreenLockObserver()
        {
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void StartObserving()
        {
            if (_isObserving) return;

            _isObserving = true;

            // 挂接系统会话切换事件，精确检测锁屏/解锁
            SystemEvents.SessionSwitch += OnSessionSwitch;

            Logger.LogInformation("Screen lock observer started (SystemEvents.SessionSwitch)");
        }

        public void StopObserving()
        {
            if (!_isObserving) return;

            _isObserving = false;
            SystemEvents.SessionSwitch -= OnSessionSwitch;

            Logger.LogInformation("Screen lock observer stopped");
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            try
            {
                switch (e.Reason)
                {
                    case SessionSwitchReason.SessionLock:
                        if (!_wasLocked)
                        {
                            _wasLocked = true;
                            Logger.LogDebug("Screen locked detected via SessionSwitch");
                            ScreenLocked?.Invoke(this, EventArgs.Empty);
                        }
                        break;

                    case SessionSwitchReason.SessionUnlock:
                        if (_wasLocked)
                        {
                            _wasLocked = false;
                            Logger.LogDebug("Screen unlocked detected via SessionSwitch");
                            ScreenUnlocked?.Invoke(this, EventArgs.Empty);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error handling session switch event");
            }
        }

        public void Dispose()
        {
            StopObserving();
        }
    }
}