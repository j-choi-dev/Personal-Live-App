#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// WebRTC Signaling (/api/video/*) 과 OBS Receiver 페이지 (/video/receiver) 요청 처리를 담당.
    /// </summary>
    /// <remarks>
    /// HTTP 요청에만 반응하므로 호출용 함수는 없음. (생성 시점부터 요청 처리를 시작.)
    /// </remarks>
    public interface IVideoSignalingContext
    {
        /// <summary>
        /// 화면 표시용 메시지 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }
    }
}
#endif
