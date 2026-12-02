using System;

namespace StudioTrackingSDK.Domain
{
    public interface IEyeTrackingDomain
    {
        /// <summary>
        /// EyeBall Angle X
        /// </summary>
        IObservable<float> OnEyeBallAngleX { get; }
        /// <summary>
        /// EyeBall Angle Y
        /// </summary>
        IObservable<float> OnEyeBallAngleY { get; }

        IObservable<float> OnEyeBlinkLeft { get; }
        IObservable<float> OnEyeBlinkRight { get; }

        /// <summary>
        /// Active 상태
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// Active 여부
        /// </summary>
        void SetIsActive( bool isValue );
        void ResetTracking();

        /// <summary>원본 프레임 1개를 가공</summary>
        void Process(FaceTrackingFrame frame);

        /// <summary>기본 자세 값으로 세팅 </summary>
        void SetToDefaultPose(TimeSpan duration);
    }
}
