using StudioTrackingSDK.Domain;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// faceframe 송신 interface
    /// </summary>
    /// <remarks>
    /// 모든 함수는 메인 스레드에서 호출할 것.
    /// udp는 손실을 전제로 하므로 전송실패는 예외로 던지지 않고 false를 반환.
    /// </remarks>
    public interface IFaceFrameSenderDomain
    {
        /// <summary> 보낼 대상이 열려 있는 지 </summary>
        bool IsOpen { get; }

        /// <summary>
        /// 보낼 대상을 open. 이미 open이면 close 후 다시 open
        /// </summary>
        /// <param name="host">받는 쪽 IPv4 주소</param>
        /// <param name="port">받는 쪽 UDP port번호</param>
        /// <param name="sessionKey">패킷마다 실을 세션 키</param>
        /// <returns>open 성공 시 true</returns>
        bool Open(string host, int port, uint sessionKey);

        /// <summary> 보낼 대상 close</summary>
        void Close();

        /// <summary>frame 1개를 보냄</summary>
        /// <returns>close거나 전송 실패 시 false</returns>
        bool Send(in FaceTrackingFrame frame);

    }
}
