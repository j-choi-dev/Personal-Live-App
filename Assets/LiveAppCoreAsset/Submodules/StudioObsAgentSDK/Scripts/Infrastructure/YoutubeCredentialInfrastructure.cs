#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.IO;
using UnityEngine;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IYoutubeCredentialDomain 구현체. 
    /// </summary>
    /// <remarks>persistentDataPath/youtube-oauth.json 에 Refresh Token 저장</remarks>
    public sealed class YoutubeCredentialInfrastructure : IYoutubeCredentialDomain
    {
        private const string FileName = "youtube-oauth.json";

        [Serializable]
        private sealed class Data
        {
            public string refreshToken;
        }

        private readonly string _filePath;

        public YoutubeCredentialInfrastructure()
        {
            // persistentDataPath 는 메인 스레드에서만 읽을 수 있으므로 생성 시점에 경로를 확정
            _filePath = Path.Combine( UnityEngine.Application.persistentDataPath, FileName );
        }

        public string LoadRefreshToken()
        {
            try
            {
                if( File.Exists( _filePath ) == false )
                {
                    return string.Empty;
                }
                string json = File.ReadAllText( _filePath );
                Data data = JsonUtility.FromJson<Data>( json );
                return data?.refreshToken ?? string.Empty;
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                return string.Empty;
            }
        }

        public bool SaveRefreshToken( string refreshToken )
        {
            if( string.IsNullOrWhiteSpace( refreshToken ) )
            {
                return false;
            }

            try
            {
                string directory = Path.GetDirectoryName( _filePath );
                if( string.IsNullOrWhiteSpace( directory ) == false )
                {
                    Directory.CreateDirectory( directory );
                }

                var data = new Data
                {
                    refreshToken = refreshToken
                };
                string json = JsonUtility.ToJson( data, true );
                File.WriteAllText( _filePath, json );
                return true;
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                return false;
            }
        }
    }
}
#endif
