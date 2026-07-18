using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Emgu.CV;
using Emgu.CV.Structure;
using Microsoft.Extensions.Logging;
using Dorso.Core;

namespace Dorso.Services
{
    public class CameraPostureDetector : IDisposable
    {
        private VideoCapture? _capture;
        private CancellationTokenSource? _cancellationTokenSource;
        private bool _isRunning = false;
        private CameraCalibrationData? _calibrationData;
        private double _intensity = 1.0;
        private double _deadZone = 0.03;
        private int _frameRate = 15;
        private readonly object _lockObject = new object();

        // 缓存的 Haar Cascade 分类器（避免每帧重新加载）
        private CascadeClassifier? _cascade;
        private bool _cascadeLoadAttempted = false;

        // 用于平滑过滤的归一化Y坐标历史值
        private readonly Queue<double> _yHistory = new Queue<double>();
        private const int HistorySize = 5;

        // 上一次离开状态的缓存，避免反复触发事件
        private bool _lastAwayState = false;

        public event Action<PostureReading>? OnPostureReading;
        public event Action<bool>? OnAwayStateChanged;

        public TrackingSource TrackingSource => TrackingSource.Camera;
        public bool IsAvailable => CheckCameraAvailable();
        public bool IsConnected => true;
        public bool IsActive => _isRunning;
        public bool IsAuthorized => CheckCameraPermission();

        public CameraPostureDetector()
        {
            try
            {
                CvInvoke.Init();
            }
            catch (Exception ex)
            {
                App.Logger?.LogWarning(ex, "Failed to init OpenCV");
            }
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public void Start(CameraCalibrationData calibration)
        {
            lock (_lockObject)
            {
                if (_isRunning) return;

                _calibrationData = calibration;
                _cancellationTokenSource = new CancellationTokenSource();

                try
                {
                    InitializeCamera();
                    _isRunning = true;
                    Task.Run(() => CaptureLoop(_cancellationTokenSource.Token));
                    Logger.LogInformation("Camera posture detector started");
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "Failed to start camera detector");
                    _isRunning = false;
                }
            }
        }

        public void Stop()
        {
            lock (_lockObject)
            {
                if (!_isRunning) return;

                _isRunning = false;
                _cancellationTokenSource?.Cancel();

                try
                {
                    _capture?.Stop();
                    _capture?.Dispose();
                    _capture = null;
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "Error stopping camera");
                }

                // 清理状态
                _yHistory.Clear();
                _lastAwayState = false;

                Logger.LogInformation("Camera posture detector stopped");
            }
        }

        private void InitializeCamera()
        {
            _capture = new VideoCapture(0);
            if (!_capture.IsOpened)
            {
                throw new Exception("Cannot open camera");
            }

            _capture.Set(Emgu.CV.CvEnum.CapProp.FrameWidth, 640);
            _capture.Set(Emgu.CV.CvEnum.CapProp.FrameHeight, 480);
            _capture.Set(Emgu.CV.CvEnum.CapProp.Fps, _frameRate);
        }

        private async Task CaptureLoop(CancellationToken cancellationToken)
        {
            var frameInterval = TimeSpan.FromMilliseconds(1000.0 / _frameRate);

            while (!cancellationToken.IsCancellationRequested && _isRunning)
            {
                Mat? frame = null;
                try
                {
                    if (_capture == null || !_capture.IsOpened) break;

                    frame = new Mat();
                    if (_capture.Read(frame) && !frame.IsEmpty)
                    {
                        var reading = ProcessFrame(frame);
                        if (reading != null)
                        {
                            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                            {
                                OnPostureReading?.Invoke(reading);
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "Error capturing frame");
                }
                finally
                {
                    frame?.Dispose();
                }

                try
                {
                    await Task.Delay(frameInterval, cancellationToken);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }
        }

        private PostureReading? ProcessFrame(Mat frame)
        {
            try
            {
                var poseEstimation = DetectHumanPose(frame);
                if (poseEstimation == null)
                {
                    // 检测不到人脸时，认为用户离开
                    if (!_lastAwayState)
                    {
                        _lastAwayState = true;
                        OnAwayStateChanged?.Invoke(true);
                    }
                    return PostureReading.Away();
                }

                var normalizedY = NormalizePoseY(poseEstimation.Value.NoseY, frame.Height);

                // 平滑过滤：使用最近5帧的平均值
                _yHistory.Enqueue(normalizedY);
                while (_yHistory.Count > HistorySize)
                {
                    _yHistory.Dequeue();
                }

                var smoothedY = 0.0;
                foreach (var v in _yHistory) smoothedY += v;
                smoothedY /= _yHistory.Count;

                var isAway = DetectIfAway(smoothedY);
                if (isAway != _lastAwayState)
                {
                    _lastAwayState = isAway;
                    OnAwayStateChanged?.Invoke(isAway);
                }

                if (isAway)
                {
                    return PostureReading.Away();
                }

                var isSlouching = EvaluatePosture(smoothedY);

                return new PostureReading
                {
                    Timestamp = DateTime.UtcNow,
                    NormalizedY = smoothedY,
                    IsSlouching = isSlouching,
                    Confidence = poseEstimation.Value.Confidence
                };
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error processing frame");
                return null;
            }
        }

        /// <summary>
        /// 使用 OpenCV 自带的 Haar Cascade 分类器检测人脸，得到鼻子的Y坐标近似值
        /// </summary>
        private PoseEstimation? DetectHumanPose(Mat frame)
        {
            try
            {
                var cascade = GetCascade();
                if (cascade == null)
                {
                    return null;
                }

                var gray = new Mat();
                CvInvoke.CvtColor(frame, gray, Emgu.CV.CvEnum.ColorConversion.Bgr2Gray);
                CvInvoke.EqualizeHist(gray, gray);

                var faces = cascade.DetectMultiScale(gray, 1.1, 5, new System.Drawing.Size(60, 60));
                gray.Dispose();

                if (faces == null || faces.Length == 0)
                {
                    return null;
                }

                // 取最大的人脸（最可能是用户）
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

                return new PoseEstimation
                {
                    NoseY = noseY,
                    Confidence = 0.7
                };
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error detecting pose");
                return null;
            }
        }

        /// <summary>
        /// 获取缓存的 Haar Cascade 分类器
        /// </summary>
        private CascadeClassifier? GetCascade()
        {
            if (_cascade != null) return _cascade;
            if (_cascadeLoadAttempted) return null;

            _cascadeLoadAttempted = true;

            var candidates = new[]
            {
                "haarcascade_frontalface_alt2.xml",
                "haarcascade_frontalface_default.xml",
                Path.Combine("Assets", "haarcascade_frontalface_alt2.xml"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haarcascade_frontalface_alt2.xml"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "haarcascade_frontalface_alt2.xml")
            };

            foreach (var path in candidates)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        _cascade = new CascadeClassifier(path);
                        Logger.LogInformation("Loaded Haar cascade from: {Path}", path);
                        return _cascade;
                    }
                }
                catch
                {
                    // 忽略加载失败，继续尝试下一个
                }
            }

            Logger.LogWarning("Haar cascade file not found in any candidate path");
            return null;
        }

        private double NormalizePoseY(double pixelY, double frameHeight)
        {
            if (frameHeight <= 0) return 0;
            return pixelY / frameHeight;
        }

        private bool DetectIfAway(double normalizedY)
        {
            // 如果归一化Y坐标超出合理范围，认为用户离开
            return normalizedY < 0.05 || normalizedY > 0.95;
        }

        private bool EvaluatePosture(double normalizedY)
        {
            if (_calibrationData == null || !_calibrationData.IsValid) return false;

            var range = _calibrationData.PostureRange;
            var deadZone = _deadZone * range;

            var goodPostureY = _calibrationData.GoodPostureY;

            var lowerBound = goodPostureY - deadZone;
            var upperBound = goodPostureY + deadZone;

            return normalizedY < lowerBound || normalizedY > upperBound;
        }

        public void UpdateParameters(double intensity, double deadZone)
        {
            _intensity = intensity;
            _deadZone = deadZone;
        }

        public List<string> GetAvailableCameras()
        {
            var cameras = new List<string>();

            for (int i = 0; i < 5; i++)
            {
                try
                {
                    using var capture = new VideoCapture(i);
                    if (capture.IsOpened)
                    {
                        cameras.Add($"Camera {i}");
                    }
                    else
                    {
                        break;
                    }
                }
                catch
                {
                    break;
                }
            }

            return cameras;
        }

        private bool CheckCameraAvailable()
        {
            try
            {
                using var capture = new VideoCapture(0);
                return capture.IsOpened;
            }
            catch
            {
                return false;
            }
        }

        private bool CheckCameraPermission()
        {
            // Windows 不需要显式申请权限，相机可用即可
            return true;
        }

        public void RequestAuthorization(Action<bool> callback)
        {
            callback(CheckCameraAvailable());
        }

        public void Dispose()
        {
            Stop();

            try
            {
                _cascade?.Dispose();
                _cascade = null;
            }
            catch
            {
                // 忽略
            }
        }
    }

    internal struct PoseEstimation
    {
        public double NoseY { get; set; }
        public double Confidence { get; set; }
    }
}
