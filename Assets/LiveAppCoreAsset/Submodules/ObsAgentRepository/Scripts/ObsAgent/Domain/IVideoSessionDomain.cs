#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// WebRTC Offer / Answer 보관을 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// sessionId 는 VideoSessionValue.TryNormalizeSessionId 로 정규화된 값을 전달.
    /// SetOffer / SetAnswer 는 SDP 가 비었거나 너무 큰 경우, 세션 또는 Offer 가 없는 경우 InvalidOperationException 으로 통지.
    /// </remarks>
    public interface IVideoSessionDomain
    {
        /// <summary>
        /// 세션의 Offer / Answer 초기화
        /// </summary>
        void Reset(string sessionId);

        /// <summary>
        /// Offer 등록 (기존 Answer 는 초기화)
        /// </summary>
        void SetOffer(string sessionId, string sdp);

        /// <summary>
        /// Answer 등록
        /// </summary>
        void SetAnswer(string sessionId, string sdp);

        /// <summary>
        /// Offer 조회
        /// </summary>
        VideoSessionValue GetOffer(string sessionId);

        /// <summary>
        /// Answer 조회
        /// </summary>
        VideoSessionValue GetAnswer(string sessionId);

        /// <summary>
        /// 모든 세션 삭제
        /// </summary>
        void Clear();
    }
}
#endif
