using StudioTrackingSDK.Domain;
using System;
using UniRx;

namespace StudioTrackingSDK.Application
{
    public class FaceTrackingContext : IFaceTrackingContext, IDisposable
    {
        /// <summary> face에 맞게 원본frame데이터 가공하는 domain</summary>
        private IFaceTrackingDomain _faceTrackingDomain;
        /// <summary> 한 frame의 원본 데이터를 가져오는 domain </summary>
        private IFaceFrameSourceDomain _frameSourceDomain;
        /// <summary> 기본 포즈로 돌아갈 타임아웃 </summary>
        private CompositeDisposable _disposables = new CompositeDisposable();

        public IObservable<float> OnFaceAngleX => _faceTrackingDomain.OnFaceAngleX;
        public IObservable<float> OnFaceAngleY => _faceTrackingDomain.OnFaceAngleY;
        public IObservable<float> OnFaceAngleZ => _faceTrackingDomain.OnFaceAngleZ;

        public bool IsActive => _faceTrackingDomain.IsActive;

        public string CurrentSelectedCharacter { get; private set; }


        public FaceTrackingContext( 
            IFaceTrackingDomain faceTrackingDomain,
            IFaceFrameSourceDomain frameSourceDomain,
            DefaultPoseRules poseRules)
        {
            _faceTrackingDomain = faceTrackingDomain;
            _frameSourceDomain  = frameSourceDomain;

            _frameSourceDomain.OnFrame  //매 프레임 처리 
                .Subscribe(OnFrame)
                .AddTo(_disposables);

            poseRules.OnFaceLost        //지정된 시간동안 얼굴 프레임이 오지 않은 경우
                .Where(_ => _faceTrackingDomain.IsActive)
                .Subscribe(_ => _faceTrackingDomain.SetToDefaultPose(DefaultPoseRules.TransitionDuration))
                .AddTo(_disposables);
        }

        private void OnFrame(FaceTrackingFrame frame)
        {
            if(_faceTrackingDomain.IsActive == false)
            {
                return;
            }

            _faceTrackingDomain.Process(frame);
        }

        public void SetCharacterID( string id )
        {
            CurrentSelectedCharacter = id;
        }

        public void SetIsActive( bool isValue )
        {
            _faceTrackingDomain.SetIsActive( isValue );
        }

        public void ResetTracking()
        {
            _faceTrackingDomain.ResetTracking();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
