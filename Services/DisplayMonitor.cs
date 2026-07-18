using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;

namespace Dorso.Services
{
    public class DisplayMonitor : IDisposable
    {
        private DispatcherTimer? _monitorTimer;
        private bool _isMonitoring = false;
        private string _lastConfigKey = "";

        public event EventHandler? DisplayConfigurationChanged;

        public DisplayMonitor()
        {
            _lastConfigKey = GetCurrentConfigKey();
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public static string GetCurrentConfigKey()
        {
            try
            {
                // 简化实现：只使用主显示器信息
                var width = (int)System.Windows.SystemParameters.PrimaryScreenWidth;
                var height = (int)System.Windows.SystemParameters.PrimaryScreenHeight;
                
                return $"Primary_{width}x{height}";
            }
            catch
            {
                return "default";
            }
        }

        public static bool IsLaptopOnlyConfiguration()
        {
            // 简化实现：始终返回false
            return false;
        }

        public void StartMonitoring()
        {
            if (_isMonitoring) return;

            _isMonitoring = true;
            _lastConfigKey = GetCurrentConfigKey();

            _monitorTimer = new DispatcherTimer();
            _monitorTimer.Interval = TimeSpan.FromSeconds(2);
            _monitorTimer.Tick += MonitorTimer_Tick;
            _monitorTimer.Start();

            Logger.LogInformation("Display monitor started");
        }

        public void StopMonitoring()
        {
            if (!_isMonitoring) return;

            _isMonitoring = false;
            _monitorTimer?.Stop();
            _monitorTimer = null;

            Logger.LogInformation("Display monitor stopped");
        }

        private void MonitorTimer_Tick(object? sender, EventArgs e)
        {
            var currentConfigKey = GetCurrentConfigKey();

            if (currentConfigKey != _lastConfigKey)
            {
                Logger.LogInformation(
                    "Display configuration changed: {OldConfig} -> {NewConfig}",
                    _lastConfigKey,
                    currentConfigKey
                );

                _lastConfigKey = currentConfigKey;
                DisplayConfigurationChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            StopMonitoring();
        }
    }
}
