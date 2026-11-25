using StudioCharacterSDK.Domain;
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
        private CompositeDisposable _disposables = new CompositeDisposable();

        public IObservable<float> OnFaceAngleX => _faceTrackingDomain.OnFaceAngleX;
        public IObservable<float> OnFaceAngleY => _faceTrackingDomain.OnFaceAngleY;
        public IObservable<float> OnFaceAngleZ => _faceTrackingDomain.OnFaceAngleZ;

        public bool IsActive => _faceTrackingDomain.IsActive;

        public string CurrentSelectedCharacter { get; private set; }

        public FaceTrackingContext( 
            IFaceTrackingDomain faceTrackingDomain,
            IFaceFrameSourceDomain frameSourceDomain )
        {
            _faceTrackingDomain = faceTrackingDomain;
            _frameSourceDomain  = frameSourceDomain;

            _frameSourceDomain.OnFrame
                .Subscribe(OnFrame)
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
