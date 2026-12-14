using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioTrackingSDK.Infrastructure
{
    public class EyeTracker : MonoBehaviour, IEyeTrackingDomain
    {
        private Subject<float> _onEyeBallAngleX = new Subject<float>();
        public IObservable<float> OnEyeBallAngleX => _onEyeBallAngleX;

        private Subject<float> _onEyeBallAngleY = new Subject<float>();
        public IObservable<float> OnEyeBallAngleY => _onEyeBallAngleY;

        private Subject<float> _onEyeBlinkLeft = new Subject<float>();
        public IObservable<float> OnEyeBlinkLeft => _onEyeBlinkLeft;

        private Subject<float> _onEyeBlinkRight = new Subject<float>();
        public IObservable<float> OnEyeBlinkRight => _onEyeBlinkRight;
        [SerializeField]
        private bool _enableTrackingDebugLog = true;

        [SerializeField, Min(1)]
        private int _trackingDebugLogInterval = 30;

        public bool IsActive { get; private set; }
        private bool _resetRequested = false;
        private bool _hasReferenceGaze = false;

        private Vector2 _referenceGaze = Vector2.zero;
        private int _referenceFaceId;

        private void UpdateEyeBlendShape( FaceTrackingFrame frame)
        {
            //ARKit은 1이 눈을 감은 상태고 캐릭터 파라미터는 1이 뜬 상태라 반전시킴
            _onEyeBlinkLeft.OnNext(1f - frame.GetBlendShape(FaceBlendShape.EyeBlinkLeft) );
            _onEyeBlinkRight.OnNext(1f - frame.GetBlendShape(FaceBlendShape.EyeBlinkRight) );
        }

        private void UpdateEyeBallDirection( FaceTrackingFrame frame)
        {
            var eyeLookInLeft = frame.GetBlendShape(FaceBlendShape.EyeLookInLeft);
            var eyeLookOutLeft = frame.GetBlendShape(FaceBlendShape.EyeLookOutLeft); 
            var eyeLookInRight = frame.GetBlendShape(FaceBlendShape.EyeLookInRight); ;
            var eyeLookOutRight = frame.GetBlendShape(FaceBlendShape.EyeLookOutRight); ;

            var eyeLookUpLeft = frame.GetBlendShape(FaceBlendShape.EyeLookUpLeft);
            var eyeLookDownLeft = frame.GetBlendShape(FaceBlendShape.EyeLookDownLeft);
            var eyeLookUpRight = frame.GetBlendShape(FaceBlendShape.EyeLookUpRight);
            var eyeLookDownRight = frame.GetBlendShape(FaceBlendShape.EyeLookDownRight);

            var eyeBallXValue = (eyeLookOutLeft - eyeLookInLeft + eyeLookInRight - eyeLookOutRight) / 2f;
            var eyeBallYValue = (eyeLookUpLeft - eyeLookDownLeft + eyeLookUpRight - eyeLookDownRight) / 2f;

            var currentGaze = new Vector2(eyeBallXValue, eyeBallYValue);

            // 리셋 요청이 있거나 얼굴이 바뀌었으면 기준 재설정
            if(_resetRequested 
            || _hasReferenceGaze && _referenceFaceId != frame.FaceId)
            {
                _referenceGaze = currentGaze;
                _referenceFaceId = frame.FaceId;
                _hasReferenceGaze = true;
                _resetRequested = false;
            }

            var outputGaze = _hasReferenceGaze
                ? currentGaze - _referenceGaze
                : currentGaze;

            _onEyeBallAngleX.OnNext(Mathf.Clamp(outputGaze.x, -1f, 1f) );
            _onEyeBallAngleY.OnNext(Mathf.Clamp(outputGaze.y, -1f, 1f));
        }
        public void Process(FaceTrackingFrame frame)
        {
            if (frame.IsTracking == false)
            {
                return;
            }

            UpdateEyeBlendShape(frame);
            UpdateEyeBallDirection(frame);
        }
        public void SetIsActive( bool isValue )
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }
    }
}