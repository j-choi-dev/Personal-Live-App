using StudioNetworkSDK.Domain;
using System;
using System.Collections.Generic;
using UniRx;


namespace StudioNetworkSDK.Application
{
    /// <summary> iPhone쪽 facelink 연결 상태 </summary>
    public enum FaceLinkClientState : byte
    {
        Idle         = 0,   //꺼진 상태
        Connecting   = 1,   //처음 연결 시도 중 (tcp연결 + 승인 대기)
        Connected    = 2,   //승인된 상태, frame 송신 중
        Reconnecting = 3,   //연결 후 예기치 않게 끊겨서 재연결 시도 중
    }

    /// <summary> iPhone 쪽 facelink 연결이 멈춘 이유 </summary>
    public enum FaceLinkClientStopReason : byte
    {
        None            = 0,    //사용자가 끊음 or 멈춘 적 없음
        Unreachable     = 1,    //처음 연결 실패 -> 주소 or 네트워크 문제
        Rejected        = 2,    ///거절된 상태 사유는 <see cref="FaceLinkRejectReason"/>
        HostClosed      = 3,    //pc가 의도적으로 종료 (Bye)
        ConnectionLost  = 4,    //재연결 제한 시간 초과 or 처음 승인 전 끊김    
    }

    /// <summary>
    /// iPhone쪽 facelink 연결 usecase
    /// </summary>
    public interface IFaceLinkClientContext
    {
        /// <summary>facelink 연결 상태</summary>
        public IReadOnlyReactiveProperty<FaceLinkClientState> State { get; }
        /// <summary>마지막으로 멈춘 이유. 멈출 때마다 알림 </summary>
        public IReadOnlyReactiveProperty<FaceLinkClientStopReason> StopReason { get; }
        /// <summary>거절 사유</summary>
        public FaceLinkRejectReason RejectReason { get; }
        /// <summary>연결된 pc주소</summary>
        public IReadOnlyReactiveProperty<string> HostAddress { get; }
        /// <summary>해당 기기 카메라가 얼굴을 감지했는지</summary>
        public IReadOnlyReactiveProperty<bool> IsFaceDetected { get; }

        /// <summary>
        /// 연결 시작
        /// </summary>
        /// <param name="hosts">pc 주소 후보. 맨 앞에서부터 시도</param>
        /// <param name="port">tcp 제어 port</param>
        /// <param name="code">연결 코드</param>
        /// <returns>이미 시작했거나 파라미터가 잘못되면 false</returns>
        public bool Connect(IReadOnlyList<string> hosts, int port, uint code);

        /// <summary>연결과 재시도를 모두 멈춤</summary>
        public void Disconnect();
    }
}
