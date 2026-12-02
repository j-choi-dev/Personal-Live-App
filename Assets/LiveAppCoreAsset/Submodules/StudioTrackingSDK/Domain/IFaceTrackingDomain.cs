using System;

namespace StudioTrackingSDK.Domain
{
    public interface IFaceTrackingDomain
    {
        /// <summary>
        /// Face Angle X
        /// </summary>
        IObservable<float> OnFaceAngleX { get; }
        /// <summary>
        /// Face Angle Y
        /// </summary>
        IObservable<float> OnFaceAngleY { get; }
        /// <summary>
        /// Face Angle Z
        /// </summary>
        IObservable<float> OnFaceAngleZ { get; }

        /// <summary>
        /// Active 상태
        /// </summary>
        bool IsActive { get; }

        void SetIsActive( bool isValue );
        void ResetTracking();

        /// <summary>원본 프레임 1개를 가공</summary>
        void Process(FaceTrackingFrame frame);

        /// <summary>기본 자세 값으로 세팅 </summary>
        void SetToDefaultPose(TimeSpan duration);
    }
}
