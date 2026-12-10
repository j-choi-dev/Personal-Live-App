

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink 제어 연결로 Sender(iPhone측) pair <see cref="IFaceLinkClientReceiverDomain"/>
    /// </summary>
    /// <remarks>모든 함수는 메인스레드에서 호출할 것. 이벤트도 메인 스레드에서 발행됨.</remarks>
    public interface IFaceLinkClientSenderDomain
    {
        /// <summary>FaceLinkHello send</summary>
        public void Send(in FaceLinkHello hello);

        /// <summary>연결 or 연결 시도 끊음</summary>
        /// <remarks>직접 끊은 것이므로 이 호출로는 Disconneted 이벤트가 발행되지 않음</remarks>
        public void Disconnect();
    }
}
