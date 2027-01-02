#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// 보안 난수 기반 Token 생성을 담당하는 Interface
    /// </summary>
    public interface ISecureTokenDomain
    {
        /// <summary>
        /// 보안 난수로 Token 생성
        /// </summary>
        /// <param name="length">Token 길이</param>
        /// <returns>생성된 Token</returns>
        string CreateToken( int length );
    }
}
#endif
