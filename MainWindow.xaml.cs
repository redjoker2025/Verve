using System;
using System.Windows;
using Dorso.Core;
using Dorso.Services;
using Dorso.UI;
using Microsoft.Extensions.Logging;

namespace Dorso
{
    public partial class MainWindow : Window
    {
        private readonly ILogger _logger;
        private MenuBarManager? _menuBarManager;
        private HotkeyManager? _hotkeyManager;
        private CameraPostureDetector? _cameraDetector;
        private PostureEngine? _postureEngine;
        private SettingsManager? _settingsManager;
        private BlurOverlayManager? _blurOverlayManager;
        private WarningOverlayManager? _warningOverlayManager;
        private DisplayMonitor? _displayMonitor;
        private ScreenLockObserver? _screenLockObserver;

        private AppState _state = AppState.Disabled;
        private bool _isEnabled = true;
        private bool _isCalibrated = false;
        private CameraCalibrationData? _cameraCalibration;
        private SettingsProfile? _activeProfile;

        public MainWindow()
        {
            _logger = App.Logger!;
            InitializeComponent();
            
            try
            {
                InitializeComponents();
                SetupEventHandlers();
                LoadSettings();
                StartMonitoring();
                
                _logger.LogInformation("MainWindow initialized successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing MainWindow");
                
                // 即使初始化失败也显示窗口（让用户看到错误）
                // 不抛出异常，让应用继续运行
            }
        }

        private void InitializeComponents()
        {
            _settingsManager = new SettingsManager();
            _cameraDetector = new CameraPostureDetector();
            _postureEngine = new PostureEngine();
            _menuBarManager = new MenuBarManager(this);
            _hotkeyManager = new HotkeyManager();
            _blurOverlayManager = new BlurOverlayManager(this);
            _warningOverlayManager = new WarningOverlayManager(this);
            _displayMonitor = new DisplayMonitor();
            _screenLockObserver = new ScreenLockObserver();
        }

        private void SetupEventHandlers()
        {
            if (_menuBarManager != null)
            {
                _menuBarManager.OnToggleEnabled += ToggleEnabled;
                _menuBarManager.OnRecalibrate += StartCalibration;
                _menuBarManager.OnShowAnalytics += ShowAnalytics;
                _menuBarManager.OnOpenSettings += OpenSettings;
                _menuBarManager.OnOpenSupport += OpenSupport;
                _menuBarManager.OnQuit += QuitApplication;
            }

            if (_cameraDetector != null)
            {
                _cameraDetector.OnPostureReading += HandlePostureReading;
                _cameraDetector.OnAwayStateChanged += HandleAwayStateChanged;
            }

            if (_hotkeyManager != null)
            {
                _hotkeyManager.OnHotkeyPressed += ToggleEnabled;
            }

            if (_displayMonitor != null)
            {
                _displayMonitor.DisplayConfigurationChanged += HandleDisplayConfigurationChanged;
            }

            if (_screenLockObserver != null)
            {
                _screenLockObserver.ScreenLocked += HandleScreenLocked;
                _screenLockObserver.ScreenUnlocked += HandleScreenUnlocked;
            }
        }

        private void LoadSettings()
        {
            try
            {
                var settings = _settingsManager?.LoadSettings();
                if (settings != null)
                {
                    _isEnabled = settings.IsEnabled;
                    _isCalibrated = settings.IsCalibrated;
                    _cameraCalibration = settings.CameraCalibration;
                    _activeProfile = settings.ActiveProfile;

                    // 应用设置到组件
                    ApplyActiveSettingsProfile();

                    _logger.LogInformation("Settings loaded successfully");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load settings");
            }
        }

        private void SaveSettings()
        {
            try
            {
                var settings = new AppSettings
                {
                    IsEnabled = _isEnabled,
                    IsCalibrated = _isCalibrated,
                    CameraCalibration = _cameraCalibration,
                    ActiveProfile = _activeProfile
                };
                _settingsManager?.SaveSettings(settings);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save settings");
            }
        }

        private void StartMonitoring()
        {
            try
            {
                _menuBarManager?.Setup();
                _displayMonitor?.StartMonitoring();
                _screenLockObserver?.StartObserving();

                ConfigureHotkey();

                if (_isCalibrated && _cameraCalibration != null)
                {
                    StartCameraMonitoring();
                    _logger.LogInformation("Camera monitoring started (already calibrated)");
                }
                else
                {
                    // 直接显示引导窗口（不依赖 Loaded 事件，因为主窗口是隐藏的）
                    ShowOnboarding();
                    _logger.LogInformation("Onboarding window shown");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting monitoring");
            }
        }

        private void ConfigureHotkey()
        {
            var shortcut = KeyboardShortcut.DefaultShortcut;
            _hotkeyManager?.Configure(_isEnabled, shortcut);
        }

        private void ToggleEnabled(object? sender, EventArgs e)
        {
            _isEnabled = !_isEnabled;
            _logger.LogInformation("Toggled enabled state to: {IsEnabled}", _isEnabled);

            if (_isEnabled)
            {
                if (_isCalibrated)
                {
                    StartCameraMonitoring();
                }
                else
                {
                    // 未校准时，提示用户通过托盘菜单开始校准，而不是自动弹窗
                    _menuBarManager?.UpdateStatus("未校准 - 请右键托盘菜单选择 Recalibrate", MenuBarIcon.Calibrating);
                }
            }
            else
            {
                StopCameraMonitoring();
                ClearOverlays();
            }

            _menuBarManager?.UpdateEnabledState(_isEnabled);
            SaveSettings();
        }

        private void StartCameraMonitoring()
        {
            if (_cameraCalibration == null)
            {
                _logger.LogWarning("Cannot start monitoring - not calibrated");
                return;
            }

            _cameraDetector?.Start(_cameraCalibration);
            _state = AppState.Monitoring;
            UpdateUIState();
        }

        private void StopCameraMonitoring()
        {
            _cameraDetector?.Stop();
            _state = AppState.Disabled;
            UpdateUIState();
        }

        private void HandlePostureReading(PostureReading reading)
        {
            if (!_isEnabled || !_isCalibrated) return;

            var result = _postureEngine?.ProcessReading(reading, _cameraCalibration!);

            if (result != null)
            {
                if (result.IsSlouching)
                {
                    ApplyWarningOverlay(result.Intensity);
                }
                else
                {
                    ClearWarningOverlay();
                }

                if (result.IsAway)
                {
                    ApplyBlurOverlay();
                }
                else
                {
                    ClearBlurOverlay();
                }
            }
        }

        private void HandleAwayStateChanged(bool isAway)
        {
            if (isAway)
            {
                ApplyBlurOverlay();
            }
            else
            {
                ClearBlurOverlay();
            }
        }

        private void ApplyBlurOverlay()
        {
            _blurOverlayManager?.Show();
        }

        private void ClearBlurOverlay()
        {
            _blurOverlayManager?.Hide();
        }

        private void ApplyWarningOverlay(double intensity)
        {
            _warningOverlayManager?.Show(intensity);
        }

        private void ClearWarningOverlay()
        {
            _warningOverlayManager?.Hide();
        }

        private void ClearOverlays()
        {
            ClearBlurOverlay();
            ClearWarningOverlay();
        }

        private void UpdateUIState()
        {
            var uiState = PostureUIState.Derive(_state, _isCalibrated, false, false, TrackingSource.Camera, false);
            _menuBarManager?.UpdateStatus(uiState.StatusText, uiState.Icon);
            _menuBarManager?.UpdateEnabledState(_isEnabled);
            _menuBarManager?.UpdateRecalibrateEnabled(_isCalibrated);
        }

        #region Menu Actions

        private void StartCalibration(object? sender, EventArgs e)
        {
            if (_cameraDetector == null) return;

            // 校准窗口需要独占摄像头，必须先停止监控
            StopCameraMonitoring();

            var calibrationWindow = new CalibrationWindow(_cameraDetector);
            calibrationWindow.Owner = this;
            calibrationWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            calibrationWindow.OnCalibrationComplete += (calibrationData) =>
            {
                _cameraCalibration = calibrationData;
                _isCalibrated = true;
                SaveSettings();
                // 校准完成后，重新启动监控（此时校准窗口已经关闭，摄像头已释放）
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    StartCameraMonitoring();
                    UpdateUIState();
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            };

            calibrationWindow.ShowDialog();
        }

        private void ShowAnalytics(object? sender, EventArgs e)
        {
            var analyticsWindow = new AnalyticsWindow();
            analyticsWindow.Owner = this;
            analyticsWindow.Show();
        }

        private void OpenSettings(object? sender, EventArgs e)
        {
            if (_settingsManager == null || _cameraDetector == null) return;

            var settingsWindow = new SettingsWindow(_settingsManager, _cameraDetector);
            settingsWindow.Owner = this;
            settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            settingsWindow.ShowDialog();

            LoadSettings();
            ApplyActiveSettingsProfile();
        }

        private void OpenSupport(object? sender, EventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "https://buymeacoffee.com/tjohnell",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to open support page");
            }
        }

        private void QuitApplication(object? sender, EventArgs e)
        {
            Cleanup();
            System.Windows.Application.Current.Shutdown();
        }

        private void ShowOnboarding()
        {
            try
            {
                _logger.LogInformation("Showing onboarding window...");

                var onboardingWindow = new OnboardingWindow();
                onboardingWindow.Owner = this;
                onboardingWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

                // 先注册 OnComplete 事件，确保事件触发时能立即开始校准
                onboardingWindow.OnComplete += () =>
                {
                    _logger.LogInformation("Onboarding completed, starting calibration...");
                    try
                    {
                        // 关闭欢迎窗口后，再显示校准窗口
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                StartCalibration(null, EventArgs.Empty);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error starting calibration from onboarding");
                            }
                        }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error in onboarding completion handler");
                    }
                };

                var result = onboardingWindow.ShowDialog();

                if (result != true)
                {
                    _logger.LogWarning("Onboarding window was closed without completion");

                    // 用户关闭了窗口，提示如何手动开始校准
                    System.Windows.MessageBox.Show(
                        "欢迎使用 Dorso！\n\n" +
                        "要开始使用姿势监测功能，请：\n" +
                        "1. 右键点击系统托盘图标（右下角）\n" +
                        "2. 选择 'Recalibrate' 开始校准\n\n" +
                        "或者按 Ctrl+Shift+D 快捷键切换启用/禁用。",
                        "Dorso - 欢迎提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error showing onboarding window");

                System.Windows.MessageBox.Show(
                    $"显示欢迎界面时出错:\n{ex.Message}\n\n您可以通过系统托盘菜单手动开始使用。",
                    "Dorso - 错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }

        #endregion

        #region Event Handlers

        private void HandleDisplayConfigurationChanged(object? sender, EventArgs e)
        {
            _blurOverlayManager?.RebuildOverlays();
            _logger.LogInformation("Display configuration changed - rebuilt overlay windows");
        }

        private void HandleScreenLocked(object? sender, EventArgs e)
        {
            _postureEngine?.HandleScreenLocked();
            _logger.LogInformation("Screen locked - paused monitoring");
        }

        private void HandleScreenUnlocked(object? sender, EventArgs e)
        {
            _postureEngine?.HandleScreenUnlocked();
            _logger.LogInformation("Screen unlocked - resumed monitoring");
        }

        private void ApplyActiveSettingsProfile()
        {
            if (_activeProfile != null && _postureEngine != null)
            {
                // 强制使用合适的灵敏度配置
                _postureEngine.UpdateParameters(
                    0.8,    // 强度 0.8（让红屏清晰可见）
                    0.15,   // 死区 0.15（5倍宽容度，避免误触发）
                    3.0     // 警告延迟 3 秒（持续弯腰才提醒）
                );

                _warningOverlayManager?.SetWarningColor(
                    System.Windows.Media.Color.FromRgb(
                        _activeProfile.WarningColor.R,
                        _activeProfile.WarningColor.G,
                        _activeProfile.WarningColor.B
                    )
                );

                if (_activeProfile.WarningMode == WarningMode.Blur)
                {
                    _blurOverlayManager?.SetIntensity(0.5);
                }
            }
        }

        #endregion

        public void Cleanup()
        {
            _logger.LogInformation("Cleaning up resources...");

            _cameraDetector?.Stop();
            _hotkeyManager?.Unregister();
            _displayMonitor?.StopMonitoring();
            _screenLockObserver?.StopObserving();
            _blurOverlayManager?.Cleanup();
            _warningOverlayManager?.Cleanup();
            _menuBarManager?.Cleanup();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Main initialization is done in constructor
        }
    }
}
