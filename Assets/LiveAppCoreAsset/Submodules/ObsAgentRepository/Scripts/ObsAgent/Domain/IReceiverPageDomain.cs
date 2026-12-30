#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// OBS Browser Source 용 WebRTC Receiver 페이지 생성을 담당하는 Interface
    /// </summary>
    public interface IReceiverPageDomain
    {
        /// <summary>
        /// Receiver 페이지 HTML 생성
        /// </summary>
        /// <param name="sessionId">정규화된 sessionId</param>
        /// <param name="agentToken">페이지에 포함할 Agent Token</param>
        /// <returns>HTML 문자열</returns>
        string Build( string sessionId, string agentToken );
    }
}
#endif
