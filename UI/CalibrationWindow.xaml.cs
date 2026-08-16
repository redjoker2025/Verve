using System;
using System.Collections.Generic;
using System.Drawing; // 添加 Bitmap 支持
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dorso.Core;
using Dorso.Services;
using Emgu.CV;
using Emgu.CV.Structure;
using Microsoft.Extensions.Logging;

namespace Dorso.UI
{
    public partial class CalibrationWindow : Window
    {
        private readonly CameraPostureDetector _cameraDetector;

        private int _currentStep = 1;
        private const int TotalSteps = 3;
        private readonly List<CalibrationSample> _samples = new List<CalibrationSample>();
        private DispatcherTimer? _captureTimer;
        private bool _isCapturing = false;
        private int _currentStepSampleCount = 0;
        private const int RequiredSamplesPerStep = 3;
        private int _noFaceConsecutiveCount = 0;
        private const int NoFaceTimeout = 60; // 连续 60 次（约30秒）未检测到人脸则给出提示

        // 摄像头相关
        private VideoCapture? _capture;
        private DispatcherTimer? _frameTimer;
        private bool _isCameraRunning = false;

        // 人脸检测器（复用）
        private CascadeClassifier? _cascade;

        public event Action<CameraCalibrationData>? OnCalibrationComplete;
        public event Action? OnCancelled;

        public CalibrationWindow(CameraPostureDetector cameraDetector)
        {
            InitializeComponent();
            _cameraDetector = cameraDetector;
            UpdateUIForStep();
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                StartCameraPreview();
            }), DispatcherPriority.Loaded);
        }

        #region 摄像头预览

        private void StartCameraPreview()
        {
            try
            {
                CameraStatusText.Text = "正在初始化摄像头...";

                _cameraDetector.RequestAuthorization((authorized) =>
                {
                    if (!authorized)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            CameraStatusText.Text = "❌ 摄像头访问被拒绝";
                            StatusMessage.Text = "请在 Windows 设置 > 隐私 > 相机 中允许此应用使用摄像头。";
                        });
                        return;
                    }

                    InitializeAndStartCamera();
                });
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error starting camera preview");
                CameraStatusText.Text = $"错误: {ex.Message}";
            }
        }

        private void InitializeAndStartCamera()
        {
            try
            {
                _capture = new VideoCapture(0);

                if (!_capture.IsOpened)
                {
                    Dispatcher.Invoke(() =>
                    {
                        CameraStatusText.Text = "❌ 无法打开摄像头";
                        StatusMessage.Text = "请检查摄像头是否已连接。";
                    });
                    return;
                }

                _capture.Set(Emgu.CV.CvEnum.CapProp.FrameWidth, 640);
                _capture.Set(Emgu.CV.CvEnum.CapProp.FrameHeight, 480);

                _isCameraRunning = true;

                Dispatcher.Invoke(() =>
                {
                    CameraStatusText.Text = "✓ 摄像头已就绪 - 请就位";
                    StartFrameCapture();
                    StartSampling();
                });

                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogInformation("Camera initialized successfully");
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error initializing camera");
                Dispatcher.Invoke(() =>
                {
                    CameraStatusText.Text = $"❌ 初始化失败: {ex.Message}";
                });
            }
        }

        private CascadeClassifier? LoadCascade()
        {
            if (_cascade != null) return _cascade;

            var candidates = new[]
            {
                "haarcascade_frontalface_alt2.xml",
                "haarcascade_frontalface_default.xml",
                System.IO.Path.Combine("Assets", "haarcascade_frontalface_alt2.xml"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haarcascade_frontalface_alt2.xml")
            };

            foreach (var path in candidates)
            {
                try
                {
                    if (System.IO.File.Exists(path))
                    {
                        _cascade = new CascadeClassifier(path);
                        return _cascade;
                    }
                }
                catch
                {
                    // 忽略
                }
            }

            try
            {
                _cascade = new CascadeClassifier("haarcascade_frontalface_alt2.xml");
            }
            catch
            {
                _cascade = null;
            }
            return _cascade;
        }

        private void StartFrameCapture()
        {
            _frameTimer = new DispatcherTimer();
            _frameTimer.Interval = TimeSpan.FromMilliseconds(66); // ~15 FPS
            _frameTimer.Tick += (s, e) => CaptureFrame();
            _frameTimer.Start();
        }

        private void CaptureFrame()
        {
            if (!_isCameraRunning || _capture == null || !_capture.IsOpened) return;

            try
            {
                using var frame = new Mat();

                // 摄像头初始化阶段可能返回空帧，简单跳过即可，下次定时器会再尝试
                if (_capture.Read(frame) && !frame.IsEmpty)
                {
                    var bitmapSource = ConvertMatToBitmapSource(frame);

                    if (bitmapSource != null && CameraPreviewImage != null)
                    {
                        CameraPreviewImage.Source = bitmapSource;
                        CameraPreviewImage.Visibility = Visibility.Visible;

                        if (!_isCapturing)
                        {
                            CameraStatusText.Visibility = Visibility.Collapsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error capturing frame");
            }
        }

        [DllImport("gdi32.dll", EntryPoint = "DeleteObject")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        private BitmapSource ConvertMatToBitmapSource(Mat mat)
        {
            try
            {
                using var bmp = mat.ToBitmap();
                var hBitmap = bmp.GetHbitmap();

                try
                {
                    var bmpSrc = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());

                    bmpSrc.Freeze(); // 让它跨线程使用
                    return bmpSrc;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error converting Mat to BitmapSource");
                return null!;
            }
        }

        private void StopCameraPreview()
        {
            _isCameraRunning = false;

            _frameTimer?.Stop();
            _frameTimer = null;

            var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

            try
            {
                _capture?.Stop();
                _capture?.Dispose();
                _capture = null;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error stopping camera");
            }

            try
            {
                _cascade?.Dispose();
                _cascade = null;
            }
            catch
            {
                // 忽略
            }

            logger.LogInformation("Camera preview stopped");
        }

        #endregion

        #region 校准采样

        private void StartSampling()
        {
            if (_isCapturing) return;

            _isCapturing = true;
            _noFaceConsecutiveCount = 0;

            if (_currentStep == 1)
            {
                _samples.Clear();
            }

            _currentStepSampleCount = 0;
            SampleCountText.Text = $"0 / {RequiredSamplesPerStep}";

            _captureTimer = new DispatcherTimer();
            _captureTimer.Interval = TimeSpan.FromMilliseconds(500); // 间隔大一些，确保采集到不同帧
            _captureTimer.Tick += CaptureTimer_Tick;
            _captureTimer.Start();

            NextButton.IsEnabled = false;
            StatusMessage.Text = "⏳ 正在自动采集姿势数据...";

            CalibrationGuideCanvas.Visibility = Visibility.Visible;

            var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
            logger.LogInformation("Started collecting samples for step {Step}", _currentStep);
        }

        private void CaptureTimer_Tick(object? sender, EventArgs e)
        {
            if (_currentStepSampleCount >= RequiredSamplesPerStep)
            {
                StopSampling();
                NextButton.IsEnabled = true;
                StatusMessage.Text = "✅ 步骤完成！点击 '下一步' 继续。";
                CalibrationGuideCanvas.Visibility = Visibility.Hidden;

                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogInformation("Step {Step} completed with {Count} samples (total: {Total})",
                    _currentStep, _currentStepSampleCount, _samples.Count);
                return;
            }

            try
            {
                // 从摄像头实时帧采集真实的姿势数据
                var normalizedY = CapturePostureFromLiveFrame();

                if (normalizedY == null)
                {
                    // 没检测到人脸，等下一帧
                    _noFaceConsecutiveCount++;
                    var stepTips = new[]
                    {
                        "",
                        "⚠️ 未检测到人脸，请确保面部在画面中并保持良好坐姿",
                        "⚠️ 未检测到人脸，请确保面部在画面中并保持弯腰姿势",
                        "⚠️ 未检测到人脸，请确保面部在画面中并保持自然坐姿"
                    };
                    StatusMessage.Text = stepTips[_currentStep];

                    // 超过超时次数，提示用户可跳过或调整
                    if (_noFaceConsecutiveCount >= NoFaceTimeout)
                    {
                        StatusMessage.Text = "⚠️ 长时间未检测到人脸，请检查摄像头是否正常，或点击'下一步'跳过此步骤（不推荐）";
                        StopSampling();
                        NextButton.IsEnabled = true;
                        CalibrationGuideCanvas.Visibility = Visibility.Hidden;
                    }
                    return;
                }

                _noFaceConsecutiveCount = 0;

                var isGoodPosture = _currentStep == 1 || _currentStep == 3;

                var sample = new CalibrationSample
                {
                    Timestamp = DateTime.UtcNow,
                    NormalizedY = normalizedY.Value,
                    IsGoodPosture = isGoodPosture
                };

                _samples.Add(sample);
                _currentStepSampleCount++;

                SampleCountText.Text = $"{_currentStepSampleCount} / {RequiredSamplesPerStep}";

                var progress = (_currentStepSampleCount / (double)RequiredSamplesPerStep) * 100;
                CalibrationProgress.Value = progress;

                var remaining = RequiredSamplesPerStep - _currentStepSampleCount;
                var stepDescriptions = new[]
                {
                    "",
                    $"📊 采集中... 剩余 {remaining} 个样本 (请保持良好坐姿)",
                    $"📊 采集中... 剩余 {remaining} 个样本 (请保持弯腰姿势)",
                    $"📊 采集中... 剩余 {remaining} 个样本 (请保持自然坐姿)"
                };

                StatusMessage.Text = stepDescriptions[_currentStep];
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error capturing calibration sample");
            }
        }

        /// <summary>
        /// 从当前摄像头帧中实时检测姿势数据
        /// </summary>
        private double? CapturePostureFromLiveFrame()
        {
            if (_capture == null || !_capture.IsOpened) return null;

            try
            {
                using var frame = new Mat();
                if (!_capture.Read(frame) || frame.IsEmpty) return null;

                var gray = new Mat();
                CvInvoke.CvtColor(frame, gray, Emgu.CV.CvEnum.ColorConversion.Bgr2Gray);
                CvInvoke.EqualizeHist(gray, gray);

                var cascade = LoadCascade();
                if (cascade == null)
                {
                    gray.Dispose();
                    return null;
                }

                var faces = cascade.DetectMultiScale(gray, 1.1, 5, new System.Drawing.Size(60, 60));
                gray.Dispose();

                if (faces == null || faces.Length == 0) return null;

                // 取最大的人脸
                var face = faces[0];
                for (int i = 1; i < faces.Length; i++)
                {
                    if (faces[i].Width * faces[i].Height > face.Width * face.Height)
                    {
                        face = faces[i];
                    }
                }

                // 鼻子大约在人脸的下1/3位置
                var noseY = face.Y + face.Height * 0.7;
                var normalizedY = noseY / frame.Height;

                return normalizedY;
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error capturing posture from live frame");
                return null;
            }
        }

        private void StopSampling()
        {
            _isCapturing = false;
            _captureTimer?.Stop();
            _captureTimer = null;
        }

        private void UpdateUIForStep()
        {
            switch (_currentStep)
            {
                case 1:
                    StepText.Text = "第1步/共3步: 保持良好坐姿";
                    StatusMessage.Text = "🎯 请坐直，保持良好姿势。系统将自动采集3个样本。";
                    break;

                case 2:
                    StepText.Text = "第2步/共3步: 故意弯腰驼背";
                    StatusMessage.Text = "🎯 现在像平时累了那样向前弯腰。系统将自动采集3个样本。";
                    break;

                case 3:
                    StepText.Text = "第3步/共3步: 回到自然位置";
                    StatusMessage.Text = "🎯 回到你自然的坐姿——不需要完美，但要舒适。系统将自动采集3个样本。";
                    break;
            }

            CalibrationProgress.Value = 0;
            SampleCountText.Text = $"0 / {RequiredSamplesPerStep}";
            NextButton.Content = _currentStep < TotalSteps ? "下一步" : "完成校准";
        }

        private void NextStep_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep < TotalSteps)
            {
                _currentStep++;
                UpdateUIForStep();
                StartSampling();
            }
            else
            {
                CompleteCalibration();
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            StopSampling();
            StopCameraPreview();
            OnCancelled?.Invoke();
            DialogResult = false;
            Close();
        }

        private void CompleteCalibration()
        {
            try
            {
                if (_samples.Count < RequiredSamplesPerStep * TotalSteps)
                {
                    MessageBox.Show(
                        this,
                        $"采集到的校准数据不足，仅采集了 {_samples.Count} 个样本（需要 {RequiredSamplesPerStep * TotalSteps} 个）。\n\n点击'下一步'跳过步骤会导致数据不足，请完整完成所有步骤后重试。",
                        "校准失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                    return;
                }

                var calibrationData = CreateCalibrationDataFromSamples();

                if (calibrationData != null && calibrationData.IsValid)
                {
                    var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                    logger.LogInformation("Calibration completed successfully: Good={Good}, Bad={Bad}, Range={Range}",
                        calibrationData.GoodPostureY, calibrationData.BadPostureY, calibrationData.PostureRange);

                    StopCameraPreview();

                    OnCalibrationComplete?.Invoke(calibrationData);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show(
                        this,
                        "校准数据无效。\n\n请确保：\n1. 良好姿势和弯腰姿势差异明显\n2. 摄像头能清晰看到面部\n3. 重新尝试校准",
                        "校准失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                }
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error completing calibration");
                MessageBox.Show(
                    this,
                    $"校准失败: {ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private CameraCalibrationData? CreateCalibrationDataFromSamples()
        {
            try
            {
                double sumGoodY = 0;
                double sumBadY = 0;
                int goodCount = 0;
                int badCount = 0;

                foreach (var sample in _samples)
                {
                    if (sample.IsGoodPosture)
                    {
                        sumGoodY += sample.NormalizedY;
                        goodCount++;
                    }
                    else
                    {
                        sumBadY += sample.NormalizedY;
                        badCount++;
                    }
                }

                if (goodCount == 0 || badCount == 0)
                {
                    var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                    logger.LogWarning("Insufficient samples: good={Good}, bad={Bad}", goodCount, badCount);
                    return null;
                }

                var avgGoodY = sumGoodY / goodCount;
                var avgBadY = sumBadY / badCount;
                var postureRange = Math.Abs(avgBadY - avgGoodY);

                if (postureRange < 0.02)
                {
                    var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                    logger.LogWarning("Posture range too small: {Range} (good={Good}, bad={Bad})",
                        postureRange, avgGoodY, avgBadY);
                    return null;
                }

                return new CameraCalibrationData
                {
                    GoodPostureY = avgGoodY,
                    BadPostureY = avgBadY,
                    NeutralY = avgGoodY, // 简化：使用良好姿势作为中性姿势
                    PostureRange = postureRange,
                    CameraID = "default"
                };
            }
            catch (Exception ex)
            {
                var logger = App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");
                logger.LogError(ex, "Error creating calibration data from samples");
                return null;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            StopSampling();
            StopCameraPreview();
        }
        #endregion
    }
}
