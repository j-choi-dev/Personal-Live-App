using System;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink 제어 연결 Receiver(pc쪽)   pair <see cref="IFaceLinkHostSenderDomain"/>
    /// </summary>
    public interface IFaceLinkHostReceiverDomain
    {
        /// <summary> listening 상태 getter </summary>
        public bool IsListening { get; }

        /// <summary> FaceLinkHostEvent getter </summary>
        public IObservable<FaceLinkHostEvent> OnEvent { get; }

        /// <summary> listening 시작 </summary>
        /// <returns>port 열지 못하면 false</returns>
        public bool StartListening(int port);

        /// <summary> listening 멈추고 모든 연결을 닫음 </summary>
        public void StopListening();
    }
}
