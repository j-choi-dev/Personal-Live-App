#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioNetworkSDK.Domain;
using StudioObsAgentSDK.Domain;
using StudioSystemSDK.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// Agent 설정 관련 Application층 구현 클래스
    /// </summary>
    public sealed class AgentConfigContext : IAgentConfigContext, IDisposable
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const string CurrentPlatformName = "Windows";
        private const bool DefaultMinimizeToTray = true;
#else
        private const string CurrentPlatformName = "macOS";
        private const bool DefaultMinimizeToTray = false;
#endif
        private const string GoogleClientIdSuffix = ".apps.googleusercontent.com";

        private readonly IObsAgentConfigDomain _obsAgentConfigDomain;
        private readonly ISecureTokenDomain _secureTokenDomain;
        private readonly IObsProcessDomain _obsProcessDomain;
        private readonly IAgentHttpServerDomain _agentHttpServerDomain;
        private readonly IFileSystemDomain _fileSystemDomain;
        private readonly ICryptoProcessDomain _cryptoProcessDomain;
        private readonly ICryptoKeySettingDomain _cryptoKeySettingDomain;
        private readonly IFileSerializeDomain _fileSerializeDomain;
        private readonly ILocalNetworkAddressDomain _localNetworkAddressDomain;

        // 설정 읽기 → 수정 → 저장이 겹치지 않도록 직렬화
        private readonly object _configLock = new object();
        private readonly object _notifyLock = new object();

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        private readonly Subject<ObsAgentConfiguration> _onConfigChanged = new Subject<ObsAgentConfiguration>();
        public IObservable<ObsAgentConfiguration> OnConfigChanged => _onConfigChanged;

        public ObsAgentConfiguration Current => _obsAgentConfigDomain.Current;

        public AgentConfigContext(
            IObsAgentConfigDomain obsAgentConfigDomain,
            ISecureTokenDomain secureTokenDomain,
            IObsProcessDomain obsProcessDomain,
            IAgentHttpServerDomain agentHttpServerDomain,
            IFileSystemDomain fileSystemDomain,
            ICryptoProcessDomain cryptoProcessDomain,
            ICryptoKeySettingDomain cryptoKeySettingDomain,
            IFileSerializeDomain fileSerializeDomain,
            ILocalNetworkAddressDomain localNetworkAddressDomain )
        {
            _obsAgentConfigDomain = obsAgentConfigDomain;
            _secureTokenDomain = secureTokenDomain;
            _obsProcessDomain = obsProcessDomain;
            _agentHttpServerDomain = agentHttpServerDomain;
            _fileSystemDomain = fileSystemDomain;
            _cryptoProcessDomain = cryptoProcessDomain;
            _cryptoKeySettingDomain = cryptoKeySettingDomain;
            _fileSerializeDomain = fileSerializeDomain;
            _localNetworkAddressDomain = localNetworkAddressDomain;
        }

        public async Task<ObsCommandResult> InitializeAsync()
        {
            try
            {
                ObsAgentConfiguration config;
                lock( _configLock )
                {
                    // 1. 저장된 설정 로드 → 2. 고정값 / 기본값 보정
                    config = CreateCompactConfiguration( _obsAgentConfigDomain.Load() );

                    // 3. Token 이 없거나 형식이 다르면 새로 생성
                    if( IsNeedRenewToken( config.agentToken ) )
                    {
                        config.agentToken = _secureTokenDomain.CreateToken( ObsAgentConstValue.AgentTokenLength );
                        PublishMessage( "저장된 Agent Token이 없거나 유효하지 않아 새 Token을 생성했습니다." );
                    }

                    // 4. 저장 (실패해도 메모리의 현재 설정으로 계속 동작)
                    if( _obsAgentConfigDomain.Save( config ) == false )
                    {
                        PublishMessage( "Agent 설정 파일 저장에 실패했습니다. 이번 실행 동안만 현재 설정을 사용합니다." );
                    }
                }
                _agentHttpServerDomain.UpdateAccessToken( config.agentToken );
                PublishMessage( $"{CurrentPlatformName}용 OBS Agent를 초기화했습니다." );

                // 5. youtubeAuth.bin (실패해도 YouTube 기능만 사용할 수 없음)
                bool isAuthLoaded = await LoadYoutubeAuthAsync();
                if( isAuthLoaded == false )
                {
                    PublishMessage( $"{ObsAgentConstValue.AuthFileName} 로드에 실패했습니다. YouTube 기능은 사용할 수 없습니다." );
                }

                PublishConfig();
                return ObsCommandResult.Ok( "OBS Agent 초기화가 완료되었습니다." );
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                PublishMessage( $"OBS Agent 초기화 실패: {exception.Message}" );
                return ObsCommandResult.Fail( exception.Message );
            }
        }

        public ObsCommandResult ApplySetting( ObsAgentSettingValue setting )
        {
            if( setting == null )
            {
                return ObsCommandResult.Fail( "설정값이 비어 있습니다." );
            }

            // 1. OBS 경로 정규화
            string obsPath = _obsProcessDomain.ResolveExecutablePath( setting.obsExecutablePath );
            if( string.IsNullOrWhiteSpace( obsPath ) )
            {
                return ObsCommandResult.Fail( "OBS 실행 파일 경로를 입력하세요." );
            }

            // 2. 입력값 검증
            string agentToken = ( setting.agentToken ?? string.Empty ).Trim();
            if( string.IsNullOrWhiteSpace( agentToken ) || agentToken.Length < ObsAgentConstValue.AgentTokenLength )
            {
                return ObsCommandResult.Fail( $"Agent Token은 {ObsAgentConstValue.AgentTokenLength}자 이상이어야 합니다." );
            }

            string obsSceneName = ( setting.obsSceneName ?? string.Empty ).Trim();
            if( string.IsNullOrWhiteSpace( obsSceneName ) )
            {
                return ObsCommandResult.Fail( "OBS Scene Name을 입력하세요." );
            }

            string obsSourceName = ( setting.obsSourceName ?? string.Empty ).Trim();
            if( string.IsNullOrWhiteSpace( obsSourceName ) )
            {
                return ObsCommandResult.Fail( "OBS Source Name을 입력하세요." );
            }

            lock( _configLock )
            {
                // 3. 새 설정 구성 (YouTube Client 정보와 공개 범위는 이전 값 유지)
                ObsAgentConfiguration previous = _obsAgentConfigDomain.Current;
                ObsAgentConfiguration updated = CreateFixedConfiguration( previous );
                updated.agentToken = agentToken;
                updated.obsExecutablePath = obsPath;
                updated.obsWebSocketPassword = setting.obsWebSocketPassword ?? string.Empty;
                updated.youtubeObsSceneName = obsSceneName;
                updated.youtubeObsSourceName = obsSourceName;

                // 4. 저장
                if( _obsAgentConfigDomain.Save( updated ) == false )
                {
                    return ObsCommandResult.Fail( "Agent 설정 저장에 실패했습니다." );
                }
            }

            // 5. 실행 중인 서버 인증 Token 반영
            _agentHttpServerDomain.UpdateAccessToken( agentToken );
            PublishConfig();
            return ObsCommandResult.Ok( "Agent 설정을 저장했습니다." );
        }

        public ObsCommandResult RegenerateToken()
        {
            string newToken = _secureTokenDomain.CreateToken( ObsAgentConstValue.AgentTokenLength );
            if( string.IsNullOrWhiteSpace( newToken ) )
            {
                return ObsCommandResult.Fail( "Agent Token 생성에 실패했습니다." );
            }

            lock( _configLock )
            {
                ObsAgentConfiguration config = _obsAgentConfigDomain.Current;
                config.agentToken = newToken;
                if( _obsAgentConfigDomain.Save( config ) == false )
                {
                    return ObsCommandResult.Fail( "Agent Token 저장에 실패했습니다." );
                }
            }

            _agentHttpServerDomain.UpdateAccessToken( newToken );
            PublishConfig();

            // Receiver 페이지에 Token 이 들어 있으므로 OBS Browser Source 를 새로고침해야 새 Token 이 적용됨
            const string message = "Agent Token을 새로 생성하고 저장했습니다. OBS Browser Source의 캐시를 새로고침하세요.";
            PublishMessage( message );
            return ObsCommandResult.Ok( message );
        }

        public string GetEndpoint()
        {
            IReadOnlyList<string> addresses = null;
            try
            {
                addresses = _localNetworkAddressDomain.GetLocalAddresses();
            }
            catch( Exception exception )
            {
                // IP 표시 실패는 Agent 실행에 영향을 주지 않음
                Debug.LogWarning( $"LAN 주소 조회 실패: {exception.Message}" );
            }

            int port = _obsAgentConfigDomain.Current.listenPort;
            if( addresses == null || addresses.Count == 0 )
            {
                return $"http://<{CurrentPlatformName}-IP>:{port}";
            }
            return $"http://{addresses[0]}:{port}";
        }

        public string CreateConnectionInfoText()
        {
            string endpoint = GetEndpoint();
            string token = _obsAgentConfigDomain.Current.agentToken ?? string.Empty;
            if( string.IsNullOrWhiteSpace( token ) )
            {
                PublishMessage( "Agent Token이 없습니다." );
                return string.Empty;
            }
            return $"Endpoint: {endpoint}\nAgent Token: {token}";
        }

        public void Dispose()
        {
            _onSystemMessageChanged.OnCompleted();
            _onSystemMessageChanged.Dispose();
            _onConfigChanged.OnCompleted();
            _onConfigChanged.Dispose();
        }

        /// <summary>
        /// youtubeAuth.bin 복호화 → Client ID / Secret 검증 → 설정 반영
        /// </summary>
        /// <returns>성공 여부</returns>
        private async Task<bool> LoadYoutubeAuthAsync()
        {
            string authFileName = ObsAgentConstValue.AuthFileName;
            try
            {
                string authPath = Path.Combine( SystemPathValue.ConfigOriginRoot, authFileName );
                PublishMessage( $"Auth 설정 파일을 읽습니다: {authPath}" );

                // 1. 파일 확인 → 2. 읽기
                if( _fileSystemDomain.IsFileExist( authPath ) == false )
                {
                    PublishMessage( $"{authFileName} 파일을 찾을 수 없습니다." );
                    return false;
                }

                string encryptedText = await _fileSystemDomain.LoadTextFile( authPath );
                if( string.IsNullOrWhiteSpace( encryptedText ) )
                {
                    PublishMessage( $"{authFileName} 내용이 비어 있습니다." );
                    return false;
                }

                // 3. 복호화
                string cryptoKey = _cryptoKeySettingDomain.CryptoKey;
                if( string.IsNullOrWhiteSpace( cryptoKey ) )
                {
                    PublishMessage( "Crypto Key가 비어 있습니다." );
                    return false;
                }

                string decryptedJson = _cryptoProcessDomain.ConvertDecryptedString( encryptedText.Trim(), cryptoKey );
                if( string.IsNullOrWhiteSpace( decryptedJson ) )
                {
                    PublishMessage( $"{authFileName} 복호화 결과가 비어 있습니다." );
                    return false;
                }

                // 4. JSON 해석 (최상위 installed)
                ObsAgentAuthFileValue authFile = _fileSerializeDomain.DeserializeFromJson<ObsAgentAuthFileValue>( decryptedJson );
                ObsAgentAuthValue auth = authFile?.installed;
                if( auth == null )
                {
                    PublishMessage( "Auth JSON에 installed 정보가 없습니다." );
                    return false;
                }

                // 5. 검증
                string clientId = auth.client_id?.Trim() ?? string.Empty;
                if( string.IsNullOrWhiteSpace( clientId ) )
                {
                    PublishMessage( $"{authFileName}에 YouTube OAuth Client ID가 없습니다." );
                    return false;
                }

                string clientSecret = auth.client_secret?.Trim() ?? string.Empty;
                if( string.IsNullOrWhiteSpace( clientSecret ) )
                {
                    PublishMessage( $"{authFileName}에 YouTube OAuth Client Secret이 없습니다." );
                    return false;
                }

                // 기본적인 Client ID 오입력 방지
                if( clientId.EndsWith( GoogleClientIdSuffix, StringComparison.OrdinalIgnoreCase ) == false )
                {
                    PublishMessage( "YouTube OAuth Client ID 형식이 올바르지 않습니다." );
                    return false;
                }

                // 6. 설정 반영
                lock( _configLock )
                {
                    ObsAgentConfiguration config = _obsAgentConfigDomain.Current;
                    config.youtubeOAuthClientId = clientId;
                    config.youtubeOAuthClientSecret = clientSecret;
                    if( _obsAgentConfigDomain.Save( config ) == false )
                    {
                        PublishMessage( "YouTube OAuth 정보를 설정 파일에 저장하지 못했습니다. 이번 실행 동안만 사용합니다." );
                    }
                }

                EditorLog( $"YouTube OAuth Client ID: {clientId}" );
                PublishMessage( $"YouTube OAuth Client ID와 Client Secret을 {authFileName}에서 불러왔습니다." );
                return true;
            }
            catch( CryptographicException exception )
            {
                PublishMessage( $"{authFileName} 복호화에 실패했습니다. Crypto Key 또는 파일 내용을 확인하세요." );
                Debug.LogWarning( $"{authFileName} 복호화 실패: {exception.GetType().Name}" );
                return false;
            }
            catch( FormatException exception )
            {
                PublishMessage( $"{authFileName} 암호화 데이터 형식이 올바르지 않습니다." );
                Debug.LogWarning( $"{authFileName} 형식 오류: {exception.GetType().Name}" );
                return false;
            }
            catch( Exception exception )
            {
                PublishMessage( $"Auth 설정 로드 실패: {exception.Message}" );
                Debug.LogException( exception );
                return false;
            }
        }

        /// <summary>
        /// 저장된 설정을 Agent 고정 설정 + 기본값 보정으로 변환
        /// </summary>
        private ObsAgentConfiguration CreateCompactConfiguration( ObsAgentConfiguration loaded )
        {
            loaded ??= new ObsAgentConfiguration();

            ObsAgentConfiguration config = CreateFixedConfiguration( loaded );
            config.agentToken = loaded.agentToken ?? string.Empty;
            config.obsExecutablePath = string.IsNullOrWhiteSpace( loaded.obsExecutablePath )
                ? _obsProcessDomain.FindDefaultExecutablePath()
                : _obsProcessDomain.ResolveExecutablePath( loaded.obsExecutablePath );
            config.obsWebSocketPassword = loaded.obsWebSocketPassword ?? string.Empty;
            config.youtubeObsSceneName = string.IsNullOrWhiteSpace( loaded.youtubeObsSceneName )
                ? ObsAgentConstValue.DefaultObsSceneName
                : loaded.youtubeObsSceneName;
            config.youtubeObsSourceName = string.IsNullOrWhiteSpace( loaded.youtubeObsSourceName )
                ? ObsAgentConstValue.DefaultObsSourceName
                : loaded.youtubeObsSourceName;
            return config;
        }

        /// <summary>
        /// 사용자가 바꿀 수 없는 고정값 + 이전 값을 유지해야 하는 항목 (YouTube Client · 공개 범위) 으로 구성
        /// </summary>
        private static ObsAgentConfiguration CreateFixedConfiguration( ObsAgentConfiguration previous )
        {
            return new ObsAgentConfiguration
            {
                listenPort = ObsAgentConstValue.AgentPort,
                allowLanClients = true,
                autoStartServer = true,

                obsWebSocketPort = ObsAgentConstValue.ObsWebSocketPort,

                profileName = string.Empty,
                sceneCollectionName = string.Empty,
                defaultSceneName = string.Empty,
                minimizeToTray = DefaultMinimizeToTray,

                setSceneAfterLaunch = false,
                startRecordingAfterLaunch = false,
                startStreamingAfterLaunch = false,

                youtubeOAuthClientId = previous.youtubeOAuthClientId ?? string.Empty,
                youtubeOAuthClientSecret = previous.youtubeOAuthClientSecret ?? string.Empty,
                youtubePrivacyStatus = string.IsNullOrWhiteSpace( previous.youtubePrivacyStatus )
                    ? ObsAgentConstValue.DefaultPrivacyStatus
                    : previous.youtubePrivacyStatus
            };
        }

        private static bool IsNeedRenewToken( string token )
        {
            if( string.IsNullOrWhiteSpace( token ) )
            {
                return true;
            }
            return token.Trim().Length != ObsAgentConstValue.AgentTokenLength;
        }

        private void PublishConfig()
        {
            lock( _notifyLock )
            {
                _onConfigChanged.OnNext( _obsAgentConfigDomain.Current );
            }
        }

        private void PublishMessage( string message )
        {
            lock( _notifyLock )
            {
                _onSystemMessageChanged.OnNext( message );
            }
        }

        /// <summary>
        /// 민감할 수 있는 상세 정보 로그 (에디터에서만 출력, 빌드에서는 호출 자체가 제거됨)
        /// </summary>
        [System.Diagnostics.Conditional( "UNITY_EDITOR" )]
        private static void EditorLog( string message )
        {
            Debug.Log( $"[OBS Agent] {message}" );
        }
    }
}
#endif
