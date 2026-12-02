using StudioTrackingSDK.Domain;
using System;
using UniRx;
namespace StudioTrackingSDK.Application
{
    public class EyeTrackingContext : IEyeTrackingContext, IDisposable
    {
        /// <summary> eye에 맞게 원본frame데이터 가공하는 domain</summary>
        private IEyeTrackingDomain _eyeTrackingDomain;
        /// <summary> 한 frame의 원본 데이터를 가져오는 domain </summary>
        private IFaceFrameSourceDomain _frameSourceDomain;
        private CompositeDisposable _disposables = new CompositeDisposable();

        public IObservable<float> OnEyeBallAngleX => _eyeTrackingDomain.OnEyeBallAngleX;

        public IObservable<float> OnEyeBallAngleY => _eyeTrackingDomain.OnEyeBallAngleY;

        public IObservable<float> OnEyeBlinkLeft => _eyeTrackingDomain.OnEyeBlinkLeft;

        public IObservable<float> OnEyeBlinkRight => _eyeTrackingDomain.OnEyeBlinkRight;
        public string CurrentSelectedCharacter { get; private set; }

        public bool IsActive => _eyeTrackingDomain.IsActive;

        public EyeTrackingContext(
            IEyeTrackingDomain eyeTrackingDomain,
            IFaceFrameSourceDomain frameSourceDomain,
            DefaultPoseRules poseRules)
        {
            _eyeTrackingDomain = eyeTrackingDomain;
            _frameSourceDomain = frameSourceDomain;

            _frameSourceDomain.OnFrame //매 프레임 처리
                .Subscribe(OnFrame)
                .AddTo(_disposables);

            poseRules.OnFaceLost       //지정된 시간동안 얼굴 프레임이 오지 않은 경우
                .Where(_ => _eyeTrackingDomain.IsActive)
                .Subscribe(_ => _eyeTrackingDomain.SetToDefaultPose(DefaultPoseRules.TransitionDuration))
                .AddTo(_disposables);
        }

        private void OnFrame(FaceTrackingFrame frame)
        {
            if (_eyeTrackingDomain.IsActive == false)
            {
                return;
            }

            _eyeTrackingDomain.Process(frame);
        }

        public void SetIsActive( bool isValue )
        {
            _eyeTrackingDomain.SetIsActive( isValue );
        }

        public void SetCharacterID( string id )
        {
            CurrentSelectedCharacter = id;
        }

        public void ResetTracking()
            => _eyeTrackingDomain.ResetTracking();


        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}