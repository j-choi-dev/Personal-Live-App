#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Security.Cryptography;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// ISecureTokenDomain 구현체. 
    /// (보안 난수를 URL-safe Base64 문자열로 변환)
    /// </summary>
    public sealed class SecureTokenInfrastructure : ISecureTokenDomain
    {
        public string CreateToken( int length )
        {
            if( length <= 0 )
            {
                return string.Empty;
            }

            // Base64 는 3 byte 당 4 문자 (length = 8 → 6 byte, 기존 Token 생성과 동일)
            int byteLength = ( length * 3 + 3 ) / 4;
            byte[] bytes = new byte[byteLength];

            using( RandomNumberGenerator random = RandomNumberGenerator.Create() )
            {
                random.GetBytes( bytes );
            }

            string token = Convert.ToBase64String( bytes )
                .Replace( '+', '-' )
                .Replace( '/', '_' )
                .TrimEnd( '=' );

            return token.Length > length ? token.Substring( 0, length ) : token;
        }
    }
}
#endif
