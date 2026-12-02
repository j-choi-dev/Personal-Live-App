using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioTrackingSDK.Infrastructure
{
    public class EyeTracker : MonoBehaviour, IEyeTrackingDomain
    {
        /// <summary>캐릭터 파라미터에서 눈을 뜬 상태의 값</summary>
        private const float EyeOpenValue = 1.0f;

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

        private float _transitionDuration = 0.1f;
        private Vector2 _lastBlink = new Vector2(EyeOpenValue, EyeOpenValue); //마지막으로 내보낸 깜빡임 정보(왼쪽, 오른쪽)
        private Vector2 _lastGaze;              //마지막으로 내보낸 시선
        private Vector2 _transitionStartBlink;  //보간 시작 시 깜빡인 지점
        private Vector2 _transitionStartGaze;   //보간 시작 시의 시선
        private bool _isTransitioning;          //기본 자세로 보간 중인지
        private float _transitionStartTime;     //보간 시작 시각


        public void Process(FaceTrackingFrame frame)
        {
            if (frame.IsTracking == false)
            {
                return;
            }

            _isTransitioning = false;  //얼굴이 다시 감지되면 보간 멈추고 실제 값 적용
            UpdateEyeBlendShape(frame);
            UpdateEyeBallDirection(frame);
        }
        public void SetIsActive( bool isValue )
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }

        public void SetToDefaultPose(TimeSpan duration)
        {
            _transitionStartBlink = _lastBlink;
            _transitionStartGaze = _lastGaze;
            _transitionStartTime = Time.unscaledTime;
            _transitionDuration = (float)duration.TotalSeconds;
            _isTransitioning = true;
        }

        private void UpdateEyeBlendShape(FaceTrackingFrame frame)
        {
            //ARKit은 1이 눈을 감은 상태고 캐릭터 파라미터는 1이 뜬 상태라 반전시킴
            EmitBlink(new Vector2(
                1.0f - frame.GetBlendShape(FaceBlendShape.EyeBlinkLeft),
                1.0f - frame.GetBlendShape(FaceBlendShape.EyeBlinkRight)));
        }

        /// <summary>보간 중일 때만 동작 </summary>
        private void Update()
        {
            if(_isTransitioning == false)
            {
                return;
            }
            if(IsActive == false)
            {
                _isTransitioning = false;
                return;
            }

            float weight = GetTransitionWeight();
            EmitBlink(Vector2.Lerp(_transitionStartBlink, new Vector2(EyeOpenValue, EyeOpenValue), weight ) );
            EmitGaze(Vector2.Lerp(_transitionStartGaze, Vector2.zero, weight));
        }

        private void UpdateEyeBallDirection(FaceTrackingFrame frame)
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
            if (_resetRequested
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

            EmitGaze(new Vector2(
                Mathf.Clamp(outputGaze.x, -1.0f, 1.0f),
                Mathf.Clamp(outputGaze.y, -1.0f, 1.0f)));
        }

        /// <summary> 보간 진행도 getter </summary>
        /// <remarks>끝까지 가면 보간 종료</remarks>
        /// <returns>0~1범위로 정규화된 보간 진행도</returns>
        private float GetTransitionWeight()
        {
            float progress = _transitionDuration <= 0.0f
                ? 1.0f
                : (Time.unscaledTime - _transitionStartTime) / _transitionDuration;

            if( progress >= 1.0f )
            {
                _isTransitioning = false;
            }

            //start - end smooth처리, 0~1 범위 밖은 clamp
            return Mathf.SmoothStep(0.0f, 1.0f, progress);
        }

        /// <summary>내보내면서 마지막 값 저장</summary>
        private void EmitBlink(Vector2 blink)
        {
            _lastBlink = blink;
            _onEyeBlinkLeft.OnNext(blink.x);
            _onEyeBlinkRight.OnNext(blink.y);
        }

        /// <summary>내보내면서 마지막 값 저장</summary>
        private void EmitGaze(Vector2 gaze)
        {
            _lastGaze = gaze;
            _onEyeBallAngleX.OnNext(gaze.x);
            _onEyeBallAngleY.OnNext(gaze.y);
        }

    }
}