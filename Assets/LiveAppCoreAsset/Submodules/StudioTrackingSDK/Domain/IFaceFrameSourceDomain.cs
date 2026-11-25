using System;

namespace StudioTrackingSDK.Domain
{
    /// <summary>
    /// Face tracking 원본 프레임을 메인 스레드에서 발행한다는 약속 정의
    /// </summary>
    /// <remarks>
    /// 현재 예상 중인 구현체는 ARKit(mobile), UDP(pc-mobile), 추후 웹캠등.
    /// 가공하지 않은 원본만 발행하고 캘리, 활성 여부는 적용하는 쪽에서 책임
    /// </remarks>
    public interface IFaceFrameSourceDomain
    {

        /// <summary>원본 frame (측정 1회에 대한 데이터)수신</summary>
        /// <remarks>
        /// OnFrame은 메인 스레드에서 발행되어야 함.
        /// 얼굴 놓친 경우에도 IsTracked=false인 frame은 발행되어야 함. 발행 안하면 이전 frame이 계속 재사용됨.
        /// </remarks>
        IObservable<FaceTrackingFrame> OnFrame { get; }
     
    }
}