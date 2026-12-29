#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using Cysharp.Threading.Tasks;
using SimpleJSON;
using StudioSystemSDK.Domain;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using UnityEngine;

namespace ObsAgent
{
    /// <summary>
    /// 사용자가 UI에서 입력하는 Agent 설정값 (View → Host 전달용)
    /// </summary>
    public sealed class ObsAgentUserSettings
    {
        public string obsExecutablePath;
        public string obsWebSocketPassword;
        public string agentToken;
        public string obsSceneName;
        public string obsSourceName;
    }

    /// <summary>
    /// OBS Agent 핵심 로직
    /// </summary>
    public sealed class ObsAgentHost : IDisposable
    {
        public const int AgentPort = 7443;
        public const int ObsWebSocketPort = 4455;
        public const int AgentTokenLength = 8;
        public const string AuthFileName = "youtubeAuth.bin";

        private const string DefaultPrivacyStatus = "unlisted";

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const string DefaultObsPath = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";
        public const string CurrentPlatformName = "Windows";
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        private const string DefaultObsExecutablePathUppercase = "/Applications/OBS.app/Contents/MacOS/OBS";
        private const string DefaultObsExecutablePathLowercase = "/Applications/OBS.app/Contents/MacOS/obs";
        public const string CurrentPlatformName = "macOS";
#endif

        private readonly object _configLock = new object();
        private readonly ConcurrentQueue<string> _pendingLogs = new ConcurrentQueue<string>();
        private readonly AESCryptoProcessor _cryptoProcessor = new AESCryptoProcessor();

        private readonly ObsAgentConfigStore _configStore;
        private readonly ObsVideoSessionStore _videoSessionStore;
        private readonly ObsAgentHttpServer _httpServer;

        private ObsAgentConfiguration _currentConfig;
        private CancellationTokenSource _lifetimeCancellation;
        private bool _isDisposed;

        /// <summary>
        /// OBS 실행/연결 테스트/녹화/송출/씬 변경 등 OBS 조작
        /// </summary>
        public ObsAgentOperations Operations { get; }

        /// <summary>
        /// YouTube Live 준비/시작/중지
        /// </summary>
        public YoutubeLiveCoordinator YoutubeLive { get; private set; }

        public bool IsServerRunning => _httpServer != null && _httpServer.IsRunning;

        /// <summary>
        /// Host 수명과 연결된 CancellationToken (Dispose 시 취소)
        /// </summary>
        public CancellationToken LifetimeToken => _lifetimeCancellation?.Token ?? CancellationToken.None;

        /// <summary>
        /// 생성자 (메인 스레드에서 호출할 것)
        /// </summary>
        /// <param name="persistentDataPath">Application.persistentDataPath</param>
        /// <param name="defaultSceneName">저장된 값이 없을 때 사용할 OBS Scene 이름</param>
        /// <param name="defaultSourceName">저장된 값이 없을 때 사용할 OBS Source 이름</param>
        public ObsAgentHost(string persistentDataPath, string defaultSceneName, string defaultSourceName)
        {
            _lifetimeCancellation = new CancellationTokenSource();
            _configStore = new ObsAgentConfigStore();

            _currentConfig = CreateCompactConfiguration(_configStore.Load(), defaultSceneName, defaultSourceName);
            if (IsNeedRenewToken(_currentConfig.agentToken))
            {
                _currentConfig.agentToken = GenerateSecureToken();
                EnqueueLog("저장된 Agent Token이 없거나 유효하지 않아 새 Token을 생성했습니다.");
            }
            _configStore.Save(_currentConfig);

            Operations = new ObsAgentOperations(GetConfigSnapshot, EnqueueLog);
            _videoSessionStore = new ObsVideoSessionStore();
            YoutubeLive = new YoutubeLiveCoordinator(GetConfigSnapshot, Operations, persistentDataPath, EnqueueLog);
            _httpServer = new ObsAgentHttpServer(GetConfigSnapshot, Operations, _videoSessionStore, YoutubeLive, EnqueueLog);

            EnqueueLog($"{CurrentPlatformName}용 OBS Agent를 초기화했습니다.");
        }

        #region Configuration

        public ObsAgentConfiguration GetConfigSnapshot()
        {
            lock (_configLock)
            {
                return _currentConfig.Clone();
            }
        }

        /// <summary>
        /// 사용자 입력값을 검증하여 설정에 반영하고 저장한다.
        /// </summary>
        /// <returns>반영된 설정 (OBS 경로는 정규화된 값)</returns>
        /// <exception cref="InvalidOperationException">입력값 검증 실패</exception>
        public ObsAgentConfiguration ApplySettings(ObsAgentUserSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            string obsPath = NormalizeObsPath(settings.obsExecutablePath);
            if (string.IsNullOrWhiteSpace(obsPath))
            {
                throw new InvalidOperationException("OBS 실행 파일 경로를 입력하세요.");
            }

            string agentToken = (settings.agentToken ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(agentToken) || agentToken.Length < AgentTokenLength)
            {
                throw new InvalidOperationException($"Agent Token은 {AgentTokenLength}자 이상이어야 합니다.");
            }

            string obsSceneName = (settings.obsSceneName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(obsSceneName))
            {
                throw new InvalidOperationException("OBS Scene Name을 입력하세요.");
            }

            string obsSourceName = (settings.obsSourceName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(obsSourceName))
            {
                throw new InvalidOperationException("OBS Source Name을 입력하세요.");
            }

            ObsAgentConfiguration previous = GetConfigSnapshot();

            var updated = new ObsAgentConfiguration
            {
                listenPort = AgentPort,
                allowLanClients = true,
                autoStartServer = true,

                agentToken = agentToken,
                obsExecutablePath = obsPath,
                obsWebSocketPort = ObsWebSocketPort,
                obsWebSocketPassword = settings.obsWebSocketPassword ?? string.Empty,

                profileName = string.Empty,
                sceneCollectionName = string.Empty,
                defaultSceneName = string.Empty,

                minimizeToTray = DefaultMinimizeToTray,
                setSceneAfterLaunch = false,
                startRecordingAfterLaunch = false,
                startStreamingAfterLaunch = false,

                youtubeOAuthClientId = previous.youtubeOAuthClientId ?? string.Empty,
                youtubeOAuthClientSecret = previous.youtubeOAuthClientSecret ?? string.Empty,

                youtubeObsSceneName = obsSceneName,
                youtubeObsSourceName = obsSourceName,
                youtubePrivacyStatus = string.IsNullOrWhiteSpace(previous.youtubePrivacyStatus) ? DefaultPrivacyStatus : previous.youtubePrivacyStatus
            };

            lock (_configLock)
            {
                _currentConfig = updated;
            }
            _configStore.Save(GetConfigSnapshot());

            return GetConfigSnapshot();
        }

        /// <summary>
        /// Agent Token을 새로 생성하여 저장한다.
        /// </summary>
        /// <returns>새 Token</returns>
        public string RegenerateAgentToken()
        {
            string newToken = GenerateSecureToken();
            lock (_configLock)
            {
                if (_currentConfig == null)
                {
                    throw new InvalidOperationException("Agent 설정이 초기화되지 않았습니다.");
                }
                _currentConfig.agentToken = newToken;
            }

            _configStore.Save(GetConfigSnapshot());
            EnqueueLog("Agent Token을 새로 생성하고 저장했습니다.");
            return newToken;
        }

        /// <summary>
        /// 클립보드 복사용 연결 정보 문자열을 생성한다.
        /// </summary>
        public string CreateConnectionInfoText()
        {
            string endpoint = GetAgentEndpoint();
            string token;
            lock (_configLock)
            {
                token = _currentConfig?.agentToken ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new InvalidOperationException("Agent Endpoint가 없습니다.");
            }
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException("Agent Token이 없습니다.");
            }

            return $"Endpoint: {endpoint}\nAgent Token: {token}";
        }

        #endregion

        #region Server

        /// <summary>
        /// Agent HTTP 서버를 (재)시작한다.
        /// </summary>
        public void StartOrRestartServer()
        {
            if (_httpServer.IsRunning)
            {
                _httpServer.Stop();
            }
            _videoSessionStore.Clear();
            _httpServer.Start();

            EnqueueLog($"Agent 서버를 시작했습니다. Port={AgentPort}");
        }

        public void StopServer()
        {
            if (_httpServer.IsRunning)
            {
                _httpServer.Stop();
                EnqueueLog("Agent 서버를 중지했습니다.");
            }
            _videoSessionStore.Clear();
        }

        #endregion

        #region YouTube Auth

        /// <summary>
        /// StreamingAssets/Config/youtubeAuth.bin 을 복호화하여 YouTube OAuth Client ID / Secret 을 설정에 반영한다.
        /// </summary>
        /// <param name="cryptoKey">CryptoKeySetting.CryptoKey</param>
        /// <returns>성공 시 Client ID, 실패 시 null</returns>
        public async UniTask<string> LoadYoutubeAuthAsync(string cryptoKey)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cryptoKey))
                {
                    throw new InvalidOperationException("Crypto Key가 비어 있습니다.");
                }

                string authPath = Path.Combine(SystemPathValue.ConfigOriginRoot, AuthFileName);
                EnqueueLog($"Auth 설정 파일을 읽습니다: {authPath}");

                if (!File.Exists(authPath))
                {
                    throw new FileNotFoundException($"{AuthFileName} 파일을 찾을 수 없습니다.", authPath);
                }

                string encryptedText = await UniTask.RunOnThreadPool(() => File.ReadAllText(authPath));
                if (string.IsNullOrWhiteSpace(encryptedText))
                {
                    throw new InvalidOperationException($"{AuthFileName} 내용이 비어 있습니다.");
                }

                string decryptedJson = _cryptoProcessor.ConvertDecryptedString(encryptedText.Trim(), cryptoKey);
                if (string.IsNullOrWhiteSpace(decryptedJson))
                {
                    throw new InvalidOperationException($"{AuthFileName} 복호화 결과가 비어 있습니다.");
                }

                ObsAgentAuthData authData = ParseAuthData(decryptedJson);

                string youtubeClientId = authData.client_id?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(youtubeClientId))
                {
                    throw new InvalidOperationException($"{AuthFileName}에 YouTube OAuth Client ID가 없습니다.");
                }

                string youtubeClientSecret = authData.client_secret?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(youtubeClientSecret))
                {
                    throw new InvalidOperationException($"{AuthFileName}에 YouTube OAuth Client Secret이 없습니다.");
                }

                // 기본적인 Client ID 오입력 방지.
                if (!youtubeClientId.EndsWith(".apps.googleusercontent.com", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("YouTube OAuth Client ID 형식이 올바르지 않습니다.");
                }

                lock (_configLock)
                {
                    if (_currentConfig == null)
                    {
                        throw new InvalidOperationException("Agent Configuration이 초기화되지 않았습니다.");
                    }
                    _currentConfig.youtubeOAuthClientId = youtubeClientId;
                    _currentConfig.youtubeOAuthClientSecret = youtubeClientSecret;
                }
                _configStore.Save(GetConfigSnapshot());

                EnqueueLog($"YouTube OAuth Client ID와 Client Secret을 {AuthFileName}에서 불러왔습니다.");
                return youtubeClientId;
            }
            catch (CryptographicException exception)
            {
                EnqueueLog($"{AuthFileName} 복호화에 실패했습니다. Crypto Key 또는 파일 내용을 확인하세요.");
                Debug.LogException(exception);
                return null;
            }
            catch (FormatException exception)
            {
                EnqueueLog($"{AuthFileName} 암호화 데이터 형식이 올바르지 않습니다.");
                Debug.LogException(exception);
                return null;
            }
            catch (Exception exception)
            {
                EnqueueLog($"Auth 설정 로드 실패: {exception.Message}");
                Debug.LogException(exception);
                return null;
            }
        }

        private static ObsAgentAuthData ParseAuthData(string decryptedJson)
        {
            if (string.IsNullOrWhiteSpace(decryptedJson))
            {
                throw new InvalidOperationException("복호화된 Auth JSON이 비어 있습니다.");
            }

            JSONNode root = JSON.Parse(decryptedJson);
            if (root == null || root["installed"] == null)
            {
                throw new InvalidOperationException("Auth JSON에 installed 정보가 없습니다.");
            }

            ObsAgentAuthData authData = JsonUtility.FromJson<ObsAgentAuthData>(root["installed"].ToString());
            if (authData == null)
            {
                throw new InvalidOperationException("Auth JSON 파싱에 실패했습니다.");
            }
            return authData;
        }

        #endregion

        #region Log

        /// <summary>
        /// 로그 추가 (어느 스레드에서도 호출 가능)
        /// </summary>
        public void EnqueueLog(string message)
        {
            _pendingLogs.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
        }

        /// <summary>
        /// 쌓인 로그를 하나 꺼낸다. (메인 스레드에서 호출)
        /// </summary>
        public bool TryDequeueLog(out string message)
        {
            return _pendingLogs.TryDequeue(out message);
        }

        #endregion

        #region Static Utility

        /// <summary>
        /// 다른 기기에서 접속할 Agent Endpoint (첫 번째 로컬 IPv4 기준)
        /// </summary>
        public static string GetAgentEndpoint()
        {
            List<string> addresses = GetLocalIpv4Addresses();
            if (addresses.Count == 0)
            {
                return $"http://<{CurrentPlatformName}-IP>:{AgentPort}";
            }
            return $"http://{addresses[0]}:{AgentPort}";
        }

        private static List<string> GetLocalIpv4Addresses()
        {
            var result = new List<string>();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface networkInterface in interfaces)
                {
                    if (networkInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    IPInterfaceProperties properties = networkInterface.GetIPProperties();
                    foreach (UnicastIPAddressInformation address in properties.UnicastAddresses)
                    {
                        IPAddress ipAddress = address.Address;
                        if (ipAddress.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }
                        if (IPAddress.IsLoopback(ipAddress))
                        {
                            continue;
                        }

                        string ip = ipAddress.ToString();
                        if (ip.StartsWith("169.254.", StringComparison.Ordinal))
                        {
                            continue;
                        }
                        if (!result.Contains(ip))
                        {
                            result.Add(ip);
                        }
                    }
                }
            }
            catch
            {
                // IP 표시 실패는 Agent 실행에 영향을 주지 않음.
            }
            return result;
        }

        private static bool IsNeedRenewToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return true;
            }
            return token.Trim().Length != AgentTokenLength;
        }

        private static string GenerateSecureToken()
        {
            byte[] bytes = new byte[6];

            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_');
        }

        /// <summary>
        /// 저장된 설정을 Compact Agent에 맞는 고정 설정으로 변환한다.
        /// </summary>
        private static ObsAgentConfiguration CreateCompactConfiguration(ObsAgentConfiguration loaded, string defaultSceneName, string defaultSourceName)
        {
            loaded ??= new ObsAgentConfiguration();
            return new ObsAgentConfiguration
            {
                listenPort = AgentPort,
                allowLanClients = true,
                autoStartServer = true,

                agentToken = loaded.agentToken ?? string.Empty,
                obsExecutablePath = string.IsNullOrWhiteSpace(loaded.obsExecutablePath) ? GetDefaultObsPath() : NormalizeObsPath(loaded.obsExecutablePath),
                obsWebSocketPort = ObsWebSocketPort,
                obsWebSocketPassword = loaded.obsWebSocketPassword ?? string.Empty,

                profileName = string.Empty,
                sceneCollectionName = string.Empty,
                defaultSceneName = string.Empty,
                minimizeToTray = DefaultMinimizeToTray,

                setSceneAfterLaunch = false,
                startRecordingAfterLaunch = false,
                startStreamingAfterLaunch = false,

                youtubeOAuthClientId = loaded.youtubeOAuthClientId ?? string.Empty,
                youtubeOAuthClientSecret = loaded.youtubeOAuthClientSecret ?? string.Empty,

                youtubeObsSceneName = string.IsNullOrWhiteSpace(loaded.youtubeObsSceneName)
                    ? (defaultSceneName ?? string.Empty)
                    : loaded.youtubeObsSceneName,

                youtubeObsSourceName = string.IsNullOrWhiteSpace(loaded.youtubeObsSourceName)
                    ? (defaultSourceName ?? string.Empty)
                    : loaded.youtubeObsSourceName,

                youtubePrivacyStatus = string.IsNullOrWhiteSpace(loaded.youtubePrivacyStatus)
                    ? DefaultPrivacyStatus
                    : loaded.youtubePrivacyStatus,
            };
        }

        private static string GetDefaultObsPath()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return DefaultObsPath;
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if( File.Exists( DefaultObsExecutablePathUppercase ) )
            {
                return DefaultObsExecutablePathUppercase;
            }
            if( File.Exists( DefaultObsExecutablePathLowercase ) )
            {
                return DefaultObsExecutablePathLowercase;
            }
            // 설치 여부를 아직 확인할 수 없을 때 보여줄 기본값
            return DefaultObsExecutablePathUppercase;
#else
            return string.Empty;
#endif
        }

        private static string NormalizeObsPath(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string path = input.Trim().Trim('"');

#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if( path.EndsWith( ".app", StringComparison.OrdinalIgnoreCase ) )
            {
                string uppercaseExecutable = Path.Combine( path, "Contents", "MacOS", "OBS" );
                if( File.Exists( uppercaseExecutable ) )
                {
                    return uppercaseExecutable;
                }

                string lowercaseExecutable = Path.Combine( path, "Contents", "MacOS", "obs" );
                if( File.Exists( lowercaseExecutable ) )
                {
                    return lowercaseExecutable;
                }
                return uppercaseExecutable;
            }
#endif
            return path;
        }

        private static bool DefaultMinimizeToTray
        {
            get
            {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                return true;
#else
                return false;
#endif
            }
        }

        #endregion

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;

            try
            {
                _lifetimeCancellation?.Cancel();
                _httpServer?.Stop();
                _videoSessionStore?.Clear();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _lifetimeCancellation?.Dispose();
                _lifetimeCancellation = null;
                YoutubeLive?.Dispose();
                YoutubeLive = null;
            }
        }
    }
}
#endif
