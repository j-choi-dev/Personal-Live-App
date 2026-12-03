

namespace StudioNetworkSDK.Domain
{
    public enum FaceLinkHostEventType : byte
    {
        HelloReceived  = 0, 
        InvalidMessage = 1, 
        Disconnected   = 2,
    }

    /// <summary>
    /// TCP host측에서 어느 연결에서 무슨 일이 있었는 지 알려주는 구조체
    /// pair <see cref="FaceLinkClientEvent"/>
    /// </summary>
    /// 종류 별로 Observable을 따로 만드는 방식으로 할 경우
    /// 메인 스레드로 넘어올 때 이벤트 간 순서가 섞일 수 있어서
    /// 이벤트를 하나로 묶어서 받은 순서를 유지함
    public readonly struct FaceLinkHostEvent
    {
        public readonly FaceLinkHostEventType Type;
        /// <summary>연결마다 다른 번호</summary>
        /// <remarks>한 실행 동안 재사용x</remarks>
        public readonly int ConnectionId;
        /// <summary> 상대가 보낸 포로토콜 버젼</summary>
        public readonly byte ProtocolVersion;
        /// <summary>받은 연결 요청</summary>
        /// <remarks>HelloReceived일 때만 의미 있음</remarks>
        public readonly FaceLinkHello Hello;

        private FaceLinkHostEvent(
            FaceLinkHostEventType type,
            int connectionId,
            byte protocolVersion,
            in FaceLinkHello hello)
        {
            Type = type;
            ConnectionId = connectionId;
            ProtocolVersion = protocolVersion;
            Hello = hello;
        }

        public static FaceLinkHostEvent CreateHelloReceived(int connectionId, byte protocolVersion, in FaceLinkHello hello)
        {
            return new FaceLinkHostEvent(FaceLinkHostEventType.HelloReceived, connectionId, protocolVersion, in hello);
        }

        public static FaceLinkHostEvent CreateInvalidMessage(int connectionId)
        {
            return new FaceLinkHostEvent(FaceLinkHostEventType.InvalidMessage, connectionId, 0, default);
        }

        public static FaceLinkHostEvent CreateDisconnected(int connectionId)
        {
            return new FaceLinkHostEvent(FaceLinkHostEventType.Disconnected, connectionId, 0, default);
        }
    }

}
