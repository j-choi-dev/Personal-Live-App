using StudioTrackingSDK.Domain;
using System;
using UniRx;

namespace StudioTrackingSDK.Application
{
    public class BodyTrackingContext : IBodyTrackingContext, IDisposable
    {
        /// <summary> body에 맞게 원본frame데이터 가공하는 domain</summary>
        private IBodyTrackingDomain _bodyTrackingDomain;
        /// <summary> 한 frame의 원본 데이터를 가져오는 domain </summary>
        private IFaceFrameSourceDomain _frameSourceDomain;
        private CompositeDisposable _disposables = new CompositeDisposable();

        public IObservable<float> OnBodyAngleX => _bodyTrackingDomain.OnBodyAngleXChanged;

        public IObservable<float> OnBodyAngleY => _bodyTrackingDomain.OnBodyAngleYChanged;

        public IObservable<float> OnBodyAngleZ => _bodyTrackingDomain.OnBodyAngleZChanged;

        public bool IsActive => _bodyTrackingDomain.IsActive;

        public string CurrentSelectedCharacter { get; private set; }

        public BodyTrackingContext(
            IBodyTrackingDomain bodyTrackingDomain,
            IFaceFrameSourceDomain frameSourceDomain,
            DefaultPoseRules poseRules)
        {
            _bodyTrackingDomain = bodyTrackingDomain;
            _frameSourceDomain = frameSourceDomain;

            _frameSourceDomain.OnFrame  //매 프레임 처리
                .Subscribe(OnFrame)
                .AddTo(_disposables);

            poseRules.OnFaceLost        //지정된 시간동안 얼굴 프레임이 오지 않은 경우
                .Where(_ => _bodyTrackingDomain.IsActive)
                .Subscribe(_ => _bodyTrackingDomain.SetToDefaultPose(DefaultPoseRules.TransitionDuration))
                .AddTo(_disposables);
        }

        private void OnFrame(FaceTrackingFrame frame)
        {
            if (_bodyTrackingDomain.IsActive == false)
            {
                return;
            }

            _bodyTrackingDomain.Process(frame);
        }

        public void SetCharacterID(string id)
        {
            CurrentSelectedCharacter = id;
        }

        public void SetIsActive(bool isValue)
        {
            _bodyTrackingDomain.SetIsActive(isValue);
        }

        public void ResetTracking()
        {
            _bodyTrackingDomain.ResetTracking();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
