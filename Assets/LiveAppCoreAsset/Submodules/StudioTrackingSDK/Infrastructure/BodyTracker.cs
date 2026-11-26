using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;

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

        /// <summary>
        /// 몸 회전값을 변경
        /// </summary>
        /// <param name="arFace">ARFace 정보</param>
        private void UpdateBodyTransform(FaceTrackingFrame frame)
        {

            var currentRotation = frame.HeadRotation;

            // face, eye와 달리 기준이 없으면 첫 프레임을 자동으로 기준으로 잡음
            if (_resetRequested ||
                (_hasReferenceRotation == false || _referenceFaceId != frame.FaceId) )
            {
                _referenceRotation = currentRotation;
                _referenceFaceId = frame.FaceId;

                _hasReferenceRotation = true;
                _resetRequested = false;
            }

            var relativeRotation = Quaternion.Inverse(_referenceRotation) * currentRotation;
            var roll = ExtractZTwistDegrees(relativeRotation);
            var amount = Mathf.Max( 0f, Mathf.Abs(roll) - _rollDeadZone );
            var outputZ = Mathf.Sign(roll) * amount * _bodyRollGain;

            if (_invertBodyRoll)
            {
                outputZ = -outputZ;
            }

            outputZ = Mathf.Clamp( outputZ, -_maximumBodyRoll, _maximumBodyRoll);

            _onBodyAngleX.OnNext(0f);
            _onBodyAngleY.OnNext(0f);
            _onBodyAngleZ.OnNext(outputZ);
        }

        private static float ExtractZTwistDegrees(Quaternion rotation)
        {
            var length = Mathf.Sqrt( rotation.z * rotation.z + rotation.w * rotation.w);
            if (length < 0.00001f)
            {
                return 0f;
            }
            var z = rotation.z / length;
            var w = rotation.w / length;

            var angle = 2f * Mathf.Atan2(z, w) * Mathf.Rad2Deg;

            return Mathf.DeltaAngle(0f, angle);
        }

        public void Process(FaceTrackingFrame frame)
        {
            if (frame.IsTracking == false)
            {
                return;
            }

            UpdateBodyTransform(frame);
        }

        public void SetIsActive(bool isValue)
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }
    }
}
