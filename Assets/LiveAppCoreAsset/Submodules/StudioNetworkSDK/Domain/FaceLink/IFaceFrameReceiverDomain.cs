

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// UDP 프레임 수진 조작(pc쪽). 보내는 쪽 <see cref="IFaceFrameSenderDomain"/>
    /// </summary>
    /// <remarks>
    /// 받은 frame 데이터는 <see cref="StudioTrackingSDK.Domain.IFaceFrameSourceDomain "/>에서 OnNext로 발행
    /// </remarks>
    public interface IFaceFrameReceiverDomain
    {
        /// <summary> Receiving상태 getter </summary>
        bool IsReceiving { get; }

        /// <summary>Receiving상태 시작</summary>
        /// <returns>port 열지 못하면 false</returns>
        bool StartReceiving(int port);

        /// <summary>Receiving상태 중단</summary>
        void StopReceiving();

        /// <summary> 이 세션 키에 맞는 frame만 받음</summary>
        void SetSession(uint sessionKey);

        /// <summary> 세션 초기화 </summary>
        void ClearSession();
    }
}
