using StudioCharacterSDK.Domain;
using System;

namespace StudioTrackingSDK.Domain
{
    public interface IBodyTrackingDomain
    {
        IObservable<float> OnBodyAngleXChanged { get; }
        IObservable<float> OnBodyAngleYChanged { get; }
        IObservable<float> OnBodyAngleZChanged { get; }
        bool IsActive { get; }
        void SetIsActive(bool isValue);
        void ResetTracking();

        /// <summary>원본 프레임 1개를 가공</summary>
        void Process(FaceTrackingFrame frame);

        /// <summary>기본 자세 값으로 세팅 </summary>
        void SetToDefaultPose(TimeSpan duration);
    }
}
