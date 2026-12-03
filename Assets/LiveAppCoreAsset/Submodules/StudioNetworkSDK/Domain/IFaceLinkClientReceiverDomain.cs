using System;
using System.Collections.Generic;
using System.Text;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink 제어 연결 Receiver(iPhone측)     pair <see cref="IFaceLinkClientSenderDomain"/>
    /// </summary>
    /// <remarks>모든 함수는 메인스레드에서 호출할 것. 이벤트도 메인 스레드에서 발행됨.</remarks>
    public interface IFaceLinkClientReceiverDomain
    {
        /// <summary>TCP 연결 여부. 연결 시도 중이면 false</summary>
        public bool IsConnected { get; }

        /// <summary>FaceLinkClientEvent getter</summary>
        public IObservable<FaceLinkClientEvent> OnEvent { get; }

        /// <summary>후보 주소를 앞에서부터 순서대로 연결 시도</summary>
        /// <remarks> 결과는 Connected or ConnectFailed 이벤트로 알림</remarks>
        /// <returns>이미 연결 중이거나 시도 중이거나 파라미터가 잘못되면 false</returns>
        public bool Connect(IReadOnlyList<string> hosts, int port);
    }
}
