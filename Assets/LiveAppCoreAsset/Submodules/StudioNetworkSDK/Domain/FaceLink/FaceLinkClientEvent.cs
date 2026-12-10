

namespace StudioNetworkSDK.Domain
{
    public enum FaceLinkClientEventType : byte
    {
        Connected = 0,      // TCP 연결 성공(승인 전)
        ConnectFailed = 1,  // 후보 주소 전부 연결 실패 
        Accepted = 2,       // 승인 받음
        Rejected = 3,       // 거절 받음
        Bye = 4,            // host의 의도적인 종료
        Disconnected = 5,   // 연결 후 끊김(상대방이 종료됨, 오류, Pong 없음, InvalidMessage)
    }

    /// <summary>
    /// TCP client측에서 발생한 이벤트에 대한 구조체
    ///  pair <see cref="FaceLinkHostEvent"/>
    /// </summary>
    /// 종류 별로 Observable을 따로 만드는 방식으로 할 경우
    /// 메인 스레드로 넘어올 때 이벤트 간 순서가 섞일 수 있어서
    /// 이벤트를 하나로 묶어서 받은 순서를 유지함
    public readonly struct FaceLinkClientEvent
    {
        public readonly FaceLinkClientEventType Type;

        public readonly string HostAddress;

        public readonly FaceLinkAccept Accept;

        public readonly FaceLinkRejectReason RejectReason;

        private FaceLinkClientEvent(
            FaceLinkClientEventType type,
            string hostAddress,
            in FaceLinkAccept accept,
            FaceLinkRejectReason rejectReason)
        {
            Type = type;
            HostAddress = hostAddress;
            Accept = accept;
            RejectReason = rejectReason;
        }

        public static FaceLinkClientEvent CreateConnected(string hostAddress)
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.Connected, hostAddress, default, default);
        }

        public static FaceLinkClientEvent CreateConnectFailed()
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.ConnectFailed, null, default, default);
        }

        public static FaceLinkClientEvent CreateAccepted(in FaceLinkAccept accept)
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.Accepted, null, in accept, default);
        }

        public static FaceLinkClientEvent CreateRejected(FaceLinkRejectReason reason)
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.Rejected, null, default, reason);
        }

        public static FaceLinkClientEvent CreateBye()
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.Bye, null, default, default);
        }

        public static FaceLinkClientEvent CreateDisconnected()
        {
            return new FaceLinkClientEvent(FaceLinkClientEventType.Disconnected, null, default, default);
        }
    }
}
