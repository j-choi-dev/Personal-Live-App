using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;
//using static UnityEditor.Rendering.CameraUI;

namespace StudioTrackingSDK.Infrastructure
{
    public class BodyTracker : MonoBehaviour, IBodyTrackingDomain
    {

        [SerializeField, Min(0f)] private float _bodyRollGain = 1f;
        [SerializeField, Min(0f)] private float _maximumBodyRoll = 10f;
        [SerializeField, Min(0f)] private float _rollDeadZone = 0.5f;

        [SerializeField]
        private bool _invertBodyRoll;

        private Subject<float> _onBodyAngleX = new Subject<float>();
        public IObservable<float> OnBodyAngleXChanged => _onBodyAngleX;

        private Subject<float> _onBodyAngleY = new Subject<float>();
        public IObservable<float> OnBodyAngleYChanged => _onBodyAngleY;

        private Subject<float> _onBodyAngleZ = new Subject<float>();
        public IObservable<float> OnBodyAngleZChanged => _onBodyAngleZ;

        public bool IsActive { get; private set; } = false;
        private bool _resetRequested = false;
        private bool _hasReferenceRotation = false;

        private Quaternion _referenceRotation = Quaternion.identity;
        private int _referenceFaceId;

        private float _transitionDuration = 0.1f;
        private float _lastRoll;            //마지막으로 내보낸 z기울기
        private float _transitionStartRoll; //보간 시작 시 값
        private float _transitionStartTime; //보간 시작 시각
        private bool _isTransitioning;      //기본 자세로 보간 중인지


        public void Process(FaceTrackingFrame frame)
        {
            if (frame.IsTracking == false)
            {
                return;
            }

            _isTransitioning = false;  //얼굴이 다시 감지되면 보간 멈추고 실제 값 적용
            UpdateBodyTransform(frame);
        }

        public void SetIsActive(bool isValue)
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }

        public void SetToDefaultPose(TimeSpan duration)
        {
            _transitionStartRoll = _lastRoll;
            _transitionStartTime = Time.unscaledTime;
            _transitionDuration = (float)duration.TotalSeconds;
            _isTransitioning = true;
        }

        /// <summary>보간 중일 때만 동작 </summary>
        private void Update()
        {
            if (_isTransitioning == false)
            {
                return;
            }
            if (IsActive == false)
            {
                _isTransitioning = false;
                return;
            }

            float weight = GetTransitionWeight();
            EmitRoll(Mathf.Lerp(_transitionStartRoll, 0.0f, weight));
        }

        /// <summary>
        /// 몸 회전값을 변경
        /// </summary>
        /// <param name="arFace">ARFace 정보</param>
        private void UpdateBodyTransform(FaceTrackingFrame frame)
        {

            var currentRotation = frame.HeadRotation;

            // face, eye와 달리 기준이 없으면 첫 프레임을 자동으로 기준으로 잡음
            if (_resetRequested ||
                (_hasReferenceRotation == false || _referenceFaceId != frame.FaceId))
            {
                _referenceRotation = currentRotation;
                _referenceFaceId = frame.FaceId;

                _hasReferenceRotation = true;
                _resetRequested = false;
            }

            var relativeRotation = Quaternion.Inverse(_referenceRotation) * currentRotation;
            var roll = ExtractZTwistDegrees(relativeRotation);
            var amount = Mathf.Max(0f, Mathf.Abs(roll) - _rollDeadZone);
            var outputZ = Mathf.Sign(roll) * amount * _bodyRollGain;

            if (_invertBodyRoll)
            {
                outputZ = -outputZ;
            }

            outputZ = Mathf.Clamp(outputZ, -_maximumBodyRoll, _maximumBodyRoll);

            EmitRoll(outputZ);
        }

        private static float ExtractZTwistDegrees(Quaternion rotation)
        {
            var length = Mathf.Sqrt(rotation.z * rotation.z + rotation.w * rotation.w);
            if (length < 0.00001f)
            {
                return 0f;
            }
            var z = rotation.z / length;
            var w = rotation.w / length;

            var angle = 2f * Mathf.Atan2(z, w) * Mathf.Rad2Deg;

            return Mathf.DeltaAngle(0f, angle);
        }

        /// <summary> 보간 진행도 getter </summary>
        /// <remarks>끝까지 가면 보간 종료</remarks>
        /// <returns>0~1범위로 정규화된 보간 진행도</returns>
        private float GetTransitionWeight()
        {
            float progress = _transitionDuration <= 0.0f
               ? 1.0f
               : (Time.unscaledTime - _transitionStartTime) / _transitionDuration;

            if(progress >= 1.0f)
            {
                _isTransitioning = false;
            }

            //start - end smooth처리, 0~1 범위 밖은 clamp
            return Mathf.SmoothStep(0.0f, 1.0f, progress); 
        }

        /// <summary>내보내면서 마지막 값 저장</summary>
        private void EmitRoll( float roll)
        {
            _lastRoll = roll;
            _onBodyAngleX.OnNext(0.0f);
            _onBodyAngleY.OnNext(0.0f);
            _onBodyAngleZ.OnNext(roll);
        }
    }
}
