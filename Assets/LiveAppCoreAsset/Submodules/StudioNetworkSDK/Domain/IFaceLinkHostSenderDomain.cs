

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink 제어 연결로 send, disconnect (pc쪽). 받는 쪽 <see cref="IFaceLinkHostReceiverDomain"/>
    /// </summary>
    public interface IFaceLinkHostSenderDomain
    {
        /// <summary> FaceLinkAccept send </summary>
        void Send(int connectionId, in FaceLinkAccept accept);

        /// <summary> FaceLinkReject send </summary>
        void Send(int connectionId, in FaceLinkReject reject);

        /// <summary>의도적인 종료(Bye)신호를 보내고 송신만 닫음</summary>
        void SendBye(int conectionId);

        /// <summary>이미 요청한 전송을 마친 뒤 연결을 막음</summary>
        void Disconnect(int connectionId);

    }
}
