using System;
using Dorso.Core;

namespace Dorso.Services
{
    public class PostureEngine
    {
        // 默认参数已调整：增大死区、降低强度、增加警告延迟
        private double _intensity = 0.8;          // 从 0.5 提到 0.8（让红屏更明显）
        private double _deadZone = 0.15;          // 从 0.03 增到 0.15（5倍宽容度）
        private double _warningOnsetDelay = 3.0;  // 从 0 增到 3 秒（持续弯腰3秒才提醒）
        private DateTime? _slouchStartTime;
        private bool _isScreenLocked = false;

        public void UpdateParameters(double intensity, double deadZone, double warningOnsetDelay)
        {
            _intensity = Math.Max(0.1, Math.Min(1.0, intensity));
            _deadZone = Math.Max(0.05, Math.Min(0.5, deadZone));
            _warningOnsetDelay = Math.Max(0, Math.Min(10.0, warningOnsetDelay));
        }

        public PostureEngineResult ProcessReading(PostureReading reading, CameraCalibrationData calibration)
        {
            if (reading.IsAway)
            {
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
                if (_slouchStartTime == null)
                {
                    _slouchStartTime = reading.Timestamp;
                }

                var slouchDuration = (reading.Timestamp - _slouchStartTime.Value).TotalSeconds;

                if (slouchDuration < _warningOnsetDelay)
                {
                    // 持续时间未达到警告延迟，不触发警告
                    isSlouching = false;
                }

                var intensity = CalculateIntensity(reading.NormalizedY, calibration);

                // 提高最大强度上限到 0.85，让红屏更明显但仍能看见屏幕
                var finalIntensity = Math.Min(0.85, intensity * _intensity);

                return new PostureEngineResult
                {
                    IsAway = false,
                    IsSlouching = isSlouching,
                    Intensity = finalIntensity,
                    Confidence = reading.Confidence
                };
            }
            else
            {
                _slouchStartTime = null;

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
            _slouchStartTime = null;
        }

        public void HandleScreenUnlocked()
        {
            _isScreenLocked = false;
        }
    }
}
