#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// YouTube Data API (Live Streaming) 호출을 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// Access Token 은 호출할 때마다 인자로 전달받음. API 오류는 예외로 통지.
    /// </remarks>
    public interface IYoutubeLiveApiDomain
    {
        /// <summary>
        /// Stream Key 로 Live Stream 검색
        /// </summary>
        /// <returns>Stream 정보</returns>
        Task<YoutubeStreamValue> FindStreamByKeyAsync( string accessToken, string streamKey, CancellationToken cancellationToken );

        /// <summary>
        /// Broadcast 생성
        /// </summary>
        /// <returns>생성된 Broadcast ID</returns>
        Task<string> CreateBroadcastAsync( string accessToken, string title, string privacyStatus, CancellationToken cancellationToken );

        /// <summary>
        /// Broadcast 와 Stream 연결
        /// </summary>
        Task BindAsync( string accessToken, string broadcastId, string streamId, CancellationToken cancellationToken );

        /// <summary>
        /// Stream 상태 조회
        /// </summary>
        /// <returns>streamStatus (예: active, inactive)</returns>
        Task<string> GetStreamStatusAsync( string accessToken, string streamId, CancellationToken cancellationToken );

        /// <summary>
        /// Broadcast 상태 조회
        /// </summary>
        /// <returns>lifeCycleStatus (예: ready, live, complete)</returns>
        Task<string> GetBroadcastStatusAsync( string accessToken, string broadcastId, CancellationToken cancellationToken );

        /// <summary>
        /// Broadcast 상태 전환
        /// </summary>
        Task TransitionAsync( string accessToken, string broadcastId, YoutubeTransitionType transitionType, CancellationToken cancellationToken );

        /// <summary>
        /// Broadcast 삭제
        /// </summary>
        Task DeleteBroadcastAsync( string accessToken, string broadcastId, CancellationToken cancellationToken );
    }
}
#endif
