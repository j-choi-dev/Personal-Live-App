#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// Google / YouTube OAuth 통신을 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// 발급받은 Token 의 보관·재사용 판단은 하지 않는다. (Context 담당)
    /// 통신 실패, 사용자 취소, 시간 초과는 예외로 통지.
    /// </remarks>
    public interface IYoutubeOAuthDomain
    {
        /// <summary>
        /// 브라우저 인증 (PKCE + Loopback Redirect) 후 Token 발급
        /// </summary>
        /// <param name="client">OAuth Client 정보</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>발급된 Token</returns>
        Task<YoutubeOAuthTokenValue> AuthorizeAsync(YoutubeClientValue client, CancellationToken cancellationToken);

        /// <summary>
        /// Refresh Token 으로 Access Token 재발급
        /// </summary>
        /// <param name="client">OAuth Client 정보</param>
        /// <param name="refreshToken">저장된 Refresh Token</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>재발급된 Token</returns>
        /// <exception cref="YoutubeRefreshTokenRejectedException">Refresh Token 이 취소 / 만료되어 거부된 경우</exception>
        Task<YoutubeOAuthTokenValue> RefreshAsync(YoutubeClientValue client, string refreshToken, CancellationToken cancellationToken);
    }
}
#endif
