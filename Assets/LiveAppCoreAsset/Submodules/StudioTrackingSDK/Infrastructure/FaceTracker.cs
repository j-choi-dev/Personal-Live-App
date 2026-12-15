using StudioTrackingSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioTrackingSDK.Infrastructure
{
    public class FaceTracker : MonoBehaviour, IFaceTrackingDomain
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
 
        private float _transitionDuration = 0.1f;
        private float _transitionStartTime;     //보간 시작 시각
        private Vector3 _transitionStartAngles; //보간 시작 angles
        private Vector3 _lastAngles;            //마지막으로 보낸  angles
        private bool _isTransitioning;          //기본 자세로 보간 중인지


        public void Process(FaceTrackingFrame frame)
        {
            if (frame.IsTracking == false)
            {
                return;
            }

            _isTransitioning = false; //얼굴 다시 감지하면 보간 멈추고 실제 값 적용
            UpdateFaceTransform(frame);
        }

        public void SetIsActive(bool isValue)
            => IsActive = isValue;

        public void ResetTracking()
        {
            _resetRequested = true;
        }

        public void SetToDefaultPose(TimeSpan duration)
        {
            _transitionStartAngles = _lastAngles;
            _transitionStartTime = Time.unscaledTime;
            _transitionDuration = (float)duration.TotalSeconds;
            _isTransitioning = true;
        }


        /// <summary>얼굴 방향을 변경</summary>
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

            //unity의 축과 live2d의 축 정의가 다르니 맞춰줌
            float yaw = Mathf.DeltaAngle(0.0f, euler.y);    //좌우
            float pitch = Mathf.DeltaAngle(0.0f, euler.x);  //상하
            float roll = Mathf.DeltaAngle(0.0f, euler.z);   //기울임

            
            // @OH 26.12.15
            // 해당 부호는 현재 LiveAppCore의 ARKitComponet 자식 오브젝트인 ARSessionOrigin의 ARHumanBodyMangeger 컴포넌트를 비활성화 한 상태 기준입니다.
            // 혹여나 활성화할 경우 전면 카메라 기준 -> 후면 카메라 월드 기준으로 바껴서 모델과 실제 유저의 회전 방향이 달라지니 
            // 임시로 여기서 설정하시거나 별도의 설정 관련 스크립트가 필요할 것입니다.
            EmitAngles(new Vector3(
                -yaw,
                pitch * 2.0f,
                -(roll *  2.0f) ));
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
            EmitAngles(Vector3.Lerp(_transitionStartAngles, Vector3.zero, weight));
        }
        
        /// <summary> 보간 진행도 getter </summary>
        /// <remarks>끝까지 가면 보간 종료</remarks>
        /// <returns>0~1범위로 정규화된 보간 진행도</returns>
        private float GetTransitionWeight()
        {
            float progress = _transitionDuration <= 0.0f
                ? 1.0f
                : (Time.unscaledTime - _transitionStartTime) / _transitionDuration;

            if(progress > 1.0f)
            {
                _isTransitioning = false;
            }

            //start - end smooth처리, 0~1 범위 밖은 clamp
            return Mathf.SmoothStep(0.0f, 1.0f, progress);
        }

        /// <summary>
        /// angles 발행하면서 마지막 값 저장
        /// </summary>
        private void EmitAngles(Vector3 angles)
        {
            _lastAngles = angles;
            _onFaceAngleX.OnNext(angles.x);
            _onFaceAngleY.OnNext(angles.y);
            _onFaceAngleZ.OnNext(angles.z);
        }


    }
}
