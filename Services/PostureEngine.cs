using System;
using Dorso.Core;

namespace Dorso.Services
{
    public class PostureEngine
    {
        private double _intensity = 0.8;
        private double _deadZone = 0.15;
        private bool _isScreenLocked = false;

        // 最低警告持续显示时间（毫秒），防止红光闪烁
        private const int MinWarningDisplayMs = 500;
        private DateTime? _lastWarningEndTime;

        public void UpdateParameters(double intensity, double deadZone, double warningOnsetDelay)
        {
            _intensity = Math.Max(0.1, Math.Min(1.0, intensity));
            _deadZone = Math.Max(0.05, Math.Min(0.5, deadZone));
            // warningOnsetDelay 参数保留但不使用，改为即时触发
        }

        public PostureEngineResult ProcessReading(PostureReading reading, CameraCalibrationData calibration)
        {
            if (reading.IsAway)
            {
                _lastWarningEndTime = null;
                return new PostureEngineResult
                {
                    IsAway = true,
                    IsSlouching = false,
                    Intensity = 0,
                    Confidence = reading.Confidence
                };
            }

            if (_isScreenLocked)
            {
                _lastWarningEndTime = null;
                return new PostureEngineResult
                {
                    IsAway = false,
                    IsSlouching = false,
                    Intensity = 0,
                    Confidence = 0
                };
            }

            var isSlouching = EvaluatePosture(reading.NormalizedY, calibration);

            if (isSlouching)
            {
                // 即时触发警告，不等待延迟
                _lastWarningEndTime = null;

                var intensity = CalculateIntensity(reading.NormalizedY, calibration);
                var finalIntensity = Math.Min(0.85, intensity * _intensity);

                return new PostureEngineResult
                {
                    IsAway = false,
                    IsSlouching = true,
                    Intensity = finalIntensity,
                    Confidence = reading.Confidence
                };
            }
            else
            {
                // 检查是否刚结束警告，如果是则保持警告一小段时间防止闪烁
                if (_lastWarningEndTime != null)
                {
                    var elapsed = (DateTime.UtcNow - _lastWarningEndTime.Value).TotalMilliseconds;
                    if (elapsed < MinWarningDisplayMs)
                    {
                        // 仍处于最低显示时间内，继续显示警告（逐渐减弱）
                        var remaining = 1.0 - (elapsed / MinWarningDisplayMs);
                        return new PostureEngineResult
                        {
                            IsAway = false,
                            IsSlouching = true,
                            Intensity = 0.15 * remaining, // 淡出效果
                            Confidence = reading.Confidence
                        };
                    }
                }

                _lastWarningEndTime = DateTime.UtcNow;

                return new PostureEngineResult
                {
                    IsAway = false,
                    IsSlouching = false,
                    Intensity = 0,
                    Confidence = reading.Confidence
                };
            }
        }

        private bool EvaluatePosture(double normalizedY, CameraCalibrationData calibration)
        {
            var range = calibration.PostureRange;
            var deadZone = _deadZone * range;

            var goodPostureY = calibration.GoodPostureY;

            var lowerBound = goodPostureY - deadZone;
            var upperBound = goodPostureY + deadZone;

            var isOutsideAcceptableRange = normalizedY < lowerBound || normalizedY > upperBound;

            return isOutsideAcceptableRange;
        }

        private double CalculateIntensity(double normalizedY, CameraCalibrationData calibration)
        {
            var goodPostureY = calibration.GoodPostureY;
            var badPostureY = calibration.BadPostureY;

            var distanceFromGood = Math.Abs(normalizedY - goodPostureY);
            var maxDistance = Math.Abs(badPostureY - goodPostureY);

            if (maxDistance == 0) return 0;

            var rawIntensity = distanceFromGood / maxDistance;

            // 需要 50% 的偏离才开始计算强度（提高触发阈值）
            rawIntensity = Math.Max(0, (rawIntensity - 0.5) * 2.0);

            return Math.Max(0, Math.Min(1.0, rawIntensity));
        }

        public void HandleScreenLocked()
        {
            _isScreenLocked = true;
            _lastWarningEndTime = null;
        }

        public void HandleScreenUnlocked()
        {
            _isScreenLocked = false;
        }
    }
}