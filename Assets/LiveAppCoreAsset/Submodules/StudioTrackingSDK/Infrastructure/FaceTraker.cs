using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioTrackingSDK.Infrastructure
{
    public class FaceTraker : MonoBehaviour, IFaceTrackingDomain
    {
        private Subject<float> _onFaceAngleX = new Subject<float>();
        public IObservable<float> OnFaceAngleX => _onFaceAngleX;

        private Subject<float> _onFaceAngleY = new Subject<float>();
        public IObservable<float> OnFaceAngleY => _onFaceAngleY;

        private Subject<float> _onFaceAngleZ = new Subject<float>();
        public IObservable<float> OnFaceAngleZ => _onFaceAngleZ;

        public bool IsActive { get; private set; } = false;
        private bool _resetRequested = false;
        private bool _hasReferenceRotation = false;

        private Quaternion _referenceRotation = Quaternion.identity;
        private int _referenceFaceId;

        /// <summary>
        /// 얼굴 방향을 변경
        /// </summary>
        /// <param name="arFace">ARFace 정보</param>
        private void UpdateFaceTransform( FaceTrackingFrame frame )
        {
            var currRot = frame.HeadRotation;

            if (_resetRequested ||
                (_hasReferenceRotation && _referenceFaceId != frame.FaceId))
            {
                _referenceRotation = currRot;
                _referenceFaceId = frame.FaceId;

                _hasReferenceRotation = true;
                _resetRequested = false;
            }

            var outputRotation = _hasReferenceRotation
                ? Quaternion.Inverse(_referenceRotation) * currRot
                : currRot;

            var euler = outputRotation.eulerAngles;

            _onFaceAngleX.OnNext(Mathf.DeltaAngle(0f, euler.x) * 2f);
            _onFaceAngleY.OnNext(Mathf.DeltaAngle(0f, euler.y));
            _onFaceAngleZ.OnNext(Mathf.DeltaAngle(0f, euler.z) * 2f);
        }

        public void Process(FaceTrackingFrame frame)
        {
            if(frame.IsTracking == false)
            {
                return;
            }

            UpdateFaceTransform(frame);
        }

        public void SetIsActive( bool isValue )
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }
    }
}
