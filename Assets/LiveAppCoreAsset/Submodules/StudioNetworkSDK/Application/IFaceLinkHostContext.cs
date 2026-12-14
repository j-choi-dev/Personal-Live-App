using UniRx;
using System.Collections.Generic;

namespace StudioNetworkSDK.Application
{
    /// <summary>
    /// pc쪽 facelink 연결 상태
    /// </summary>
    public enum FaceLinkConnectionState : byte
    {
        Idle      = 0, //꺼진 상태(port 닫힘)   
        Hosting   = 1, //대기 중(코드 표시, 접속 대기)
        Connected = 2, //기기 하나 승인되고 연결됨
    }

    /// <summary>
    /// pc쪽 facelink연결 usecase 
    /// </summary>
    public interface IFaceLinkHostContext
    {
        /// <summary> faceLink 연결 상태</summary>
        IReadOnlyReactiveProperty<FaceLinkConnectionState> State { get; }
        /// <summary>현재 연결 코드</summary>
        IReadOnlyReactiveProperty<uint> PairingCode { get; }
        /// <summary>연결된 기기 이름</summary>
        IReadOnlyReactiveProperty<string> ConnectedDeviceName { get; }
        /// <summary>연결 중인 상태에서 최근 frame을 받았는지에 대한 flag</summary>
        IReadOnlyReactiveProperty<bool> IsReceivingFrames { get; }
        /// <summary>마지막으로 받은 frame에서 얼굴이 감지되었는지에 대한 flag</summary>
        IReadOnlyReactiveProperty<bool> IsFaceDetected { get; }
        /// <summary> 해당 pc의 LAN 주소 후보. 대기 시작 때 갱신하고 꺼져 있으면 빈 목록 </summary>
        IReadOnlyReactiveProperty<IReadOnlyList<string>> HostAddresses { get; }

        /// <summary>
        /// 접속 대기 시작. 연결 코드 새로 생성
        /// </summary>
        /// <param name="controlPort">tcp제어 port</param>
        /// <param name="dataPort">udp frame port</param>
        bool StartHosting(int controlPort, int dataPort);

        /// <summary>대기 중단 및 연결된 기기 끊음</summary>
        void StopHosting();

        /// <summary>연결 코드 재생성</summary>
        void RegenerateCode();

        /// <summary>연결된 기기만 끊고 대기는 유지</summary>
        void DisconnectDevice();
    }
}
