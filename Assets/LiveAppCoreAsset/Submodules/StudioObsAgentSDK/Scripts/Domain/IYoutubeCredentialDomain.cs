#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// YouTube Refresh Token 보관을 담당하는 Interface
    /// </summary>
    public interface IYoutubeCredentialDomain
    {
        /// <summary>
        /// 저장된 Refresh Token 로드
        /// </summary>
        /// <returns>Refresh Token (없으면 빈 문자열)</returns>
        string LoadRefreshToken();

        /// <summary>
        /// Refresh Token 저장
        /// </summary>
        /// <param name="refreshToken">저장할 Refresh Token</param>
        /// <returns>저장 성공 여부</returns>
        bool SaveRefreshToken( string refreshToken );
    }
}
#endif
