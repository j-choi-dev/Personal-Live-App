using System;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink 제어 연결 Receiver(pc쪽)보내는 쪽 <see cref="IFaceLinkControlSenderDomain"/>
    /// </summary>
    public interface IFaceLinkControlReceiverDomain
    {
        /// <summary> listening 상태 getter </summary>
        bool IsListening { get; }

        /// <summary> FaceLinkControlEvent getter </summary>
        IObservable<FaceLinkControlEvent> OnEvent { get; }

        /// <summary> listening 시작 </summary>
        /// <returns>port 열지 못하면 false</returns>
        bool StartListening(int port);

        /// <summary> listening 멈추고 모든 연결을 닫음 </summary>
        void StopListening();
    }
}
