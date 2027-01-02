#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using StudioSystemSDK.Domain;
using System;
using System.Threading;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// YouTube 방송 관련 Application층 구현 클래스
    /// </summary>
    /// <remarks>
    /// 상태 머신 도중 (대기 루프 등) 에 Access Token 확보 담당
    /// </remarks>
    public sealed class YoutubeLiveContext : IYoutubeLiveContext, IDisposable
    {
        private const int PollingIntervalMilliseconds = 1000;
        private const string StreamActiveStatus = "active";
        private const string BroadcastLiveStatus = "live";

        // 암호화하여 저장한 Refresh Token 의 접두사 (없으면 이전 버전의 평문으로 판단)
        private const string EncryptedTokenPrefix = "enc:";

        private readonly IObsAgentConfigDomain _obsAgentConfigDomain;
        private readonly IYoutubeOAuthDomain _youtubeOAuthDomain;
        private readonly IYoutubeCredentialDomain _youtubeCredentialDomain;
        private readonly IYoutubeLiveApiDomain _youtubeLiveApiDomain;
        private readonly IObsWebSocketDomain _obsWebSocketDomain;
        private readonly IAgentHttpServerDomain _agentHttpServerDomain;
        private readonly IFileSerializeDomain _fileSerializeDomain;
        private readonly ICryptoProcessDomain _cryptoProcessDomain;
        private readonly ICryptoKeySettingDomain _cryptoKeySettingDomain;

        private readonly object _stateLock = new object();
        private readonly object _notifyLock = new object();
        private readonly SemaphoreSlim _tokenGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _lifetimeCancellation = new CancellationTokenSource();
        private readonly IDisposable _requestSubscription;

        private YoutubeLiveState _state = YoutubeLiveState.IDLE;
        private string _message = "대기 중";
        private YoutubePreparedSessionValue _prepared;

        // Access Token 캐시 (_tokenGate 안에서만 접근)
        private YoutubeOAuthTokenValue _cachedToken;

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        private readonly Subject<YoutubeLiveState> _onStateChanged = new Subject<YoutubeLiveState>();
        public IObservable<YoutubeLiveState> OnStateChanged => _onStateChanged;

        public YoutubeLiveContext(
            IObsAgentConfigDomain obsAgentConfigDomain,
            IYoutubeOAuthDomain youtubeOAuthDomain,
            IYoutubeCredentialDomain youtubeCredentialDomain,
            IYoutubeLiveApiDomain youtubeLiveApiDomain,
            IObsWebSocketDomain obsWebSocketDomain,
            IAgentHttpServerDomain agentHttpServerDomain,
            IFileSerializeDomain fileSerializeDomain,
            ICryptoProcessDomain cryptoProcessDomain,
            ICryptoKeySettingDomain cryptoKeySettingDomain)
        {
            _obsAgentConfigDomain = obsAgentConfigDomain;
            _youtubeOAuthDomain = youtubeOAuthDomain;
            _youtubeCredentialDomain = youtubeCredentialDomain;
            _youtubeLiveApiDomain = youtubeLiveApiDomain;
            _obsWebSocketDomain = obsWebSocketDomain;
            _agentHttpServerDomain = agentHttpServerDomain;
            _fileSerializeDomain = fileSerializeDomain;
            _cryptoProcessDomain = cryptoProcessDomain;
            _cryptoKeySettingDomain = cryptoKeySettingDomain;

            _requestSubscription = _agentHttpServerDomain.OnRequestReceived.Subscribe(OnRequestReceived);
        }

        public YoutubeLiveStatusResponse GetStatus()
        {
            lock (_stateLock)
            {
                return CreateStatus(_state != YoutubeLiveState.FAILED, _state, _message, _prepared?.BroadcastId);
            }
        }

        public YoutubeLiveStatusResponse BeginPrepare(YoutubeLivePrepareRequest request)
        {
            // 1. 요청 검증
            if (TryValidatePrepareRequest(request, out string error) == false)
            {
                lock (_stateLock)
                {
                    return CreateStatus(false, _state, error, _prepared?.BroadcastId);
                }
            }

            // 2. 상태 확인 → PREPARING
            bool isAccepted = TryBeginTransition(
                state => state == YoutubeLiveState.IDLE || state == YoutubeLiveState.FAILED,
                YoutubeLiveState.PREPARING,
                "방송 준비를 시작했습니다.",
                "현재 상태에서는 다시 준비할 수 없습니다.",
                true,
                out YoutubeLiveStatusResponse rejected);
            if (isAccepted == false)
            {
                return rejected;
            }

            _ = Task.Run(() => PrepareCoreAsync(CloneRequest(request), _lifetimeCancellation.Token));
            return GetStatus();
        }

        public YoutubeLiveStatusResponse BeginStart()
        {
            bool isAccepted = TryBeginTransition(
                state => state == YoutubeLiveState.READY,
                YoutubeLiveState.STARTING,
                "OBS 송출을 시작합니다.",
                "방송 준비가 완료되지 않았습니다.",
                false,
                out YoutubeLiveStatusResponse rejected);
            if (isAccepted == false)
            {
                return rejected;
            }

            _ = Task.Run(() => StartCoreAsync(_lifetimeCancellation.Token));
            return GetStatus();
        }

        public YoutubeLiveStatusResponse BeginStop()
        {
            bool isAccepted = TryBeginTransition(
                state => state == YoutubeLiveState.LIVE || state == YoutubeLiveState.STARTING,
                YoutubeLiveState.STOPPING,
                "방송을 종료합니다.",
                "현재 방송 중이 아닙니다.",
                false,
                out YoutubeLiveStatusResponse rejected);
            if (isAccepted == false)
            {
                return rejected;
            }

            _ = Task.Run(() => StopCoreAsync(_lifetimeCancellation.Token));
            return GetStatus();
        }

        public void Dispose()
        {
            _requestSubscription?.Dispose();
            _lifetimeCancellation.Cancel();
            _lifetimeCancellation.Dispose();
            _onSystemMessageChanged.OnCompleted();
            _onSystemMessageChanged.Dispose();
            _onStateChanged.OnCompleted();
            _onStateChanged.Dispose();
        }

        #region Broadcast Flow

        private async Task PrepareCoreAsync(YoutubeLivePrepareRequest request, CancellationToken cancellationToken)
        {
            string broadcastId = null;
            string accessToken = null;
            try
            {
                // 3. Access Token 확보
                SetStatus(YoutubeLiveState.PREPARING, "YouTube 인증을 확인합니다.");
                accessToken = await GetAccessTokenAsync(cancellationToken);

                // 4. Stream Key 로 Stream 조회
                YoutubeStreamValue stream = await _youtubeLiveApiDomain.FindStreamByKeyAsync(accessToken, request.streamKey, cancellationToken);

                // 5. OBS 출력 설정
                SetStatus(YoutubeLiveState.PREPARING, "OBS 출력 설정을 적용합니다.");
                ObsAgentConfiguration config = _obsAgentConfigDomain.Current;
                var output = new ObsYoutubeOutputValue
                {
                    Width = request.width,
                    Height = request.height,
                    SceneName = config.youtubeObsSceneName,
                    SourceName = config.youtubeObsSourceName,
                    RtmpsUrl = stream.RtmpsIngestionAddress,
                    StreamKey = request.streamKey
                };
                ObsCommandResult obsResult = await _obsWebSocketDomain.ApplyYoutubeOutputAsync(CreateConnection(config), output, cancellationToken);
                if (obsResult.IsSuccess == false)
                {
                    throw new InvalidOperationException(obsResult.Message);
                }

                // 6. Broadcast 생성 → 7. Stream 연결
                SetStatus(YoutubeLiveState.PREPARING, "YouTube Broadcast를 생성합니다.");
                broadcastId = await _youtubeLiveApiDomain.CreateBroadcastAsync(accessToken, request.title, config.youtubePrivacyStatus, cancellationToken);

                SetStatus(YoutubeLiveState.PREPARING, "YouTube Stream을 Broadcast에 연결합니다.");
                await _youtubeLiveApiDomain.BindAsync(accessToken, broadcastId, stream.StreamId, cancellationToken);

                // 8. READY
                lock (_stateLock)
                {
                    _prepared = new YoutubePreparedSessionValue
                    {
                        BroadcastId = broadcastId,
                        StreamId = stream.StreamId,
                        Title = request.title,
                        Width = request.width,
                        Height = request.height
                    };
                }
                SetStatus(YoutubeLiveState.READY, "방송 준비가 완료되었습니다.");

                // 비공개(unlisted) 방송은 ID 만 알면 시청할 수 있으므로 에디터에서만 출력
                EditorLog($"YouTube 방송 준비 완료. BroadcastId={broadcastId}");
                PublishMessage("YouTube 방송 준비가 완료되었습니다.");
            }
            catch (Exception exception)
            {
                // Broadcast 를 만든 뒤 실패했으면 정리
                if (string.IsNullOrWhiteSpace(broadcastId) == false && string.IsNullOrWhiteSpace(accessToken) == false)
                {
                    try
                    {
                        await _youtubeLiveApiDomain.DeleteBroadcastAsync(accessToken, broadcastId, CancellationToken.None);
                    }
                    catch (Exception cleanupException)
                    {
                        Debug.LogWarning($"YouTube Broadcast 정리 실패: {cleanupException.Message}");
                    }
                }
                SetStatus(YoutubeLiveState.FAILED, exception.Message);
                PublishMessage($"YouTube 방송 준비 실패: {exception.Message}");
            }
        }

        private async Task StartCoreAsync(CancellationToken cancellationToken)
        {
            YoutubePreparedSessionValue session;
            lock (_stateLock)
            {
                session = _prepared;
            }
            if (session == null)
            {
                SetStatus(YoutubeLiveState.FAILED, "Prepared Session이 없습니다.");
                return;
            }

            ObsConnectionValue connection = CreateConnection(_obsAgentConfigDomain.Current);
            bool isObsStarted = false;
            try
            {
                // 1. OBS 송출 시작
                ObsCommandResult startResult = await _obsWebSocketDomain.RequestAsync(connection, ObsRequestType.StartStream, cancellationToken);
                if (startResult.IsSuccess == false)
                {
                    throw new InvalidOperationException(startResult.Message);
                }
                isObsStarted = true;

                // 2. YouTube 가 영상 입력을 인식할 때까지 대기
                SetStatus(YoutubeLiveState.STARTING, "YouTube 서버가 영상 입력을 인식할 때까지 기다립니다.");
                await WaitForStreamActiveAsync(session.StreamId, cancellationToken);

                // 3. LIVE 전환 → 4. 전환 완료 대기
                SetStatus(YoutubeLiveState.STARTING, "YouTube 방송을 LIVE 상태로 전환합니다.");
                string accessToken = await GetAccessTokenAsync(cancellationToken);
                await _youtubeLiveApiDomain.TransitionAsync(accessToken, session.BroadcastId, YoutubeTransitionType.Live, cancellationToken);
                await WaitForBroadcastStateAsync(session.BroadcastId, BroadcastLiveStatus, cancellationToken);

                SetStatus(YoutubeLiveState.LIVE, "YouTube LIVE 방송 중입니다.");
                PublishMessage("YouTube LIVE 방송을 시작했습니다.");
            }
            catch (Exception exception)
            {
                // OBS 송출만 시작된 상태로 남지 않도록 정리
                if (isObsStarted)
                {
                    ObsCommandResult stopResult = await _obsWebSocketDomain.RequestAsync(connection, ObsRequestType.StopStream, CancellationToken.None);
                    if (stopResult.IsSuccess == false)
                    {
                        Debug.LogWarning($"OBS 송출 정리 실패: {stopResult.Message}");
                    }
                }
                SetStatus(YoutubeLiveState.READY, $"방송 시작 실패: {exception.Message}");
                PublishMessage($"YouTube 방송 시작 실패: {exception.Message}");
            }
        }

        private async Task StopCoreAsync(CancellationToken cancellationToken)
        {
            YoutubePreparedSessionValue session;
            lock (_stateLock)
            {
                session = _prepared;
            }

            try
            {
                // 1. OBS 송출 중지
                ObsCommandResult stopResult = await _obsWebSocketDomain.RequestAsync(CreateConnection(_obsAgentConfigDomain.Current), ObsRequestType.StopStream, cancellationToken);
                if (stopResult.IsSuccess == false)
                {
                    throw new InvalidOperationException(stopResult.Message);
                }

                // 2. Broadcast 완료 처리
                if (session != null && string.IsNullOrWhiteSpace(session.BroadcastId) == false)
                {
                    string accessToken = await GetAccessTokenAsync(cancellationToken);
                    await _youtubeLiveApiDomain.TransitionAsync(accessToken, session.BroadcastId, YoutubeTransitionType.Complete, cancellationToken);
                }

                lock (_stateLock)
                {
                    _prepared = null;
                }
                SetStatus(YoutubeLiveState.IDLE, "방송이 종료되었습니다.");
                PublishMessage("YouTube 방송을 종료했습니다.");
            }
            catch (Exception exception)
            {
                SetStatus(YoutubeLiveState.FAILED, $"방송 종료 실패: {exception.Message}");
                PublishMessage($"YouTube 방송 종료 실패: {exception.Message}");
            }
        }

        private async Task WaitForStreamActiveAsync(string streamId, CancellationToken cancellationToken)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(ObsAgentConstValue.YoutubeWaitTimeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                string accessToken = await GetAccessTokenAsync(cancellationToken);
                string status = await _youtubeLiveApiDomain.GetStreamStatusAsync(accessToken, streamId, cancellationToken);
                if (string.Equals(status, StreamActiveStatus, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                await Task.Delay(PollingIntervalMilliseconds, cancellationToken);
            }
            throw new TimeoutException($"YouTube가 {ObsAgentConstValue.YoutubeWaitTimeoutSeconds}초 안에 Stream을 active 상태로 인식하지 못했습니다.");
        }

        private async Task WaitForBroadcastStateAsync(string broadcastId, string expected, CancellationToken cancellationToken)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(ObsAgentConstValue.YoutubeWaitTimeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                string accessToken = await GetAccessTokenAsync(cancellationToken);
                string status = await _youtubeLiveApiDomain.GetBroadcastStatusAsync(accessToken, broadcastId, cancellationToken);
                if (string.Equals(status, expected, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                await Task.Delay(PollingIntervalMilliseconds, cancellationToken);
            }
            throw new TimeoutException($"YouTube Broadcast가 {expected} 상태로 전환되지 않았습니다.");
        }

        #endregion

        #region Access Token

        /// <summary>
        /// Access Token 확보 (캐시 → 저장된 Refresh Token → 브라우저 인증)
        /// </summary>
        /// <remarks>
        /// Refresh Token 이 거부된 경우 (취소 / 만료) 에만 브라우저 인증을 진행.
        /// 통신 오류 등은 다시 시도하면 성공할 수 있으므로 브라우저를 띄우지 않고 실패로 종료.
        /// </remarks>
        private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            await _tokenGate.WaitAsync(cancellationToken);
            try
            {
                // 1. 캐시가 만료 직전이 아니면 그대로 사용
                if (_cachedToken != null &&
                    string.IsNullOrWhiteSpace(_cachedToken.AccessToken) == false &&
                    DateTime.UtcNow < _cachedToken.ExpiresUtc.AddMinutes(-ObsAgentConstValue.AccessTokenRefreshMarginMinutes))
                {
                    return _cachedToken.AccessToken;
                }

                // 2. Client 정보
                YoutubeClientValue client = CreateClient(_obsAgentConfigDomain.Current);

                // 3. 저장된 Refresh Token 으로 재발급
                YoutubeOAuthTokenValue token = null;
                string refreshToken = LoadRefreshToken();
                if (string.IsNullOrWhiteSpace(refreshToken) == false)
                {
                    try
                    {
                        token = await _youtubeOAuthDomain.RefreshAsync(client, refreshToken, cancellationToken);
                        EditorLog("저장된 Refresh Token으로 Access Token을 재발급했습니다.");
                    }
                    catch (YoutubeRefreshTokenRejectedException exception)
                    {
                        PublishMessage($"{exception.Message} 브라우저에서 다시 로그인하세요.");
                    }
                }

                // 4. Refresh Token 이 없거나 거부됨 → 브라우저 인증
                if (token == null)
                {
                    PublishMessage("브라우저에서 Google / YouTube 로그인을 진행하세요.");
                    token = await _youtubeOAuthDomain.AuthorizeAsync(client, cancellationToken);
                }

                // 5. 새 Refresh Token 저장 (실패해도 이번 실행은 계속 가능)
                if (string.IsNullOrWhiteSpace(token.RefreshToken) == false &&
                    string.Equals(token.RefreshToken, refreshToken, StringComparison.Ordinal) == false)
                {
                    if (SaveRefreshToken(token.RefreshToken) == false)
                    {
                        PublishMessage("YouTube 인증 정보를 저장하지 못했습니다. 다음 실행 시 다시 로그인해야 합니다.");
                    }
                }

                // 6. 캐시 갱신
                _cachedToken = token;
                EditorLog($"Access Token 만료 시각 (UTC): {token.ExpiresUtc:O}");
                return token.AccessToken;
            }
            finally
            {
                _tokenGate.Release();
            }
        }

        private static YoutubeClientValue CreateClient(ObsAgentConfiguration config)
        {
            if (string.IsNullOrWhiteSpace(config.youtubeOAuthClientId) || string.IsNullOrWhiteSpace(config.youtubeOAuthClientSecret))
            {
                throw new InvalidOperationException($"YouTube OAuth Client 정보가 없습니다. {ObsAgentConstValue.AuthFileName}을 확인하세요.");
            }
            return new YoutubeClientValue
            {
                ClientId = config.youtubeOAuthClientId,
                ClientSecret = config.youtubeOAuthClientSecret
            };
        }

        #endregion

        #region HTTP Request

        /// <remarks>
        /// 서버는 통지를 직렬화하므로 여기서는 담당 경로인지만 판단하고 처리는 Thread Pool로 이관.
        /// (서버 구독이 끊기지 않도록 모든 예외를 이 곳에서 처리.)
        /// </remarks>
        private void OnRequestReceived(AgentHttpRequestValue request)
        {
            try
            {
                switch (request.Route)
                {
                    case AgentApiRoute.YoutubePrepare:
                    case AgentApiRoute.YoutubeStart:
                    case AgentApiRoute.YoutubeStop:
                    case AgentApiRoute.YoutubeStatus:
                        _ = Task.Run(() => HandleRequestSafely(request));
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void HandleRequestSafely(AgentHttpRequestValue request)
        {
            try
            {
                YoutubeLiveStatusResponse response;
                switch (request.Route)
                {
                    case AgentApiRoute.YoutubePrepare:
                        response = ParsePrepareRequest(request.Body, out YoutubeLivePrepareRequest body)
                            ? BeginPrepare(body)
                            : CreateStatus(false, GetState(), "요청 JSON 형식이 올바르지 않습니다.", null);
                        break;
                    case AgentApiRoute.YoutubeStart:
                        response = BeginStart();
                        break;
                    case AgentApiRoute.YoutubeStop:
                        response = BeginStop();
                        break;
                    default:
                        // 상태 조회는 실패 상태여도 조회 자체는 성공
                        _agentHttpServerDomain.RespondJson(request.RequestId, 200, GetStatus());
                        return;
                }
                _agentHttpServerDomain.RespondJson(request.RequestId, response.success ? 200 : 400, response);
            }
            catch (Exception exception)
            {
                PublishMessage($"YouTube 요청 처리 실패: {exception.Message}");
                _agentHttpServerDomain.RespondJson(request.RequestId, 500, CreateStatus(false, GetState(), exception.Message, null));
            }
        }

        private bool ParsePrepareRequest(string json, out YoutubeLivePrepareRequest request)
        {
            request = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }
            request = _fileSerializeDomain.DeserializeFromJson<YoutubeLivePrepareRequest>(json);
            return request != null;
        }

        #endregion

        private static bool TryValidatePrepareRequest(YoutubeLivePrepareRequest request, out string error)
        {
            error = string.Empty;
            if (request == null)
            {
                error = "방송 준비 요청이 비어 있습니다.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(request.title))
            {
                error = "방송 제목이 비어 있습니다.";
                return false;
            }
            if (request.title.Trim().Length > ObsAgentConstValue.YoutubeTitleMaxLength)
            {
                error = $"YouTube 방송 제목은 {ObsAgentConstValue.YoutubeTitleMaxLength}자를 초과할 수 없습니다.";
                return false;
            }

            bool isValidResolution = (request.width == 1920 && request.height == 1080) || (request.width == 1080 && request.height == 1920);
            if (isValidResolution == false)
            {
                error = "지원 해상도는 1920x1080 또는 1080x1920입니다.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(request.streamKey))
            {
                error = "YouTube Stream Key가 비어 있습니다.";
                return false;
            }
            return true;
        }

        private static YoutubeLivePrepareRequest CloneRequest(YoutubeLivePrepareRequest source)
        {
            return new YoutubeLivePrepareRequest
            {
                title = source.title.Trim(),
                width = source.width,
                height = source.height,
                streamKey = source.streamKey.Trim()
            };
        }

        private static ObsConnectionValue CreateConnection(ObsAgentConfiguration config)
        {
            return new ObsConnectionValue
            {
                Host = ObsAgentConstValue.ObsWebSocketHost,
                Port = config.obsWebSocketPort,
                Password = config.obsWebSocketPassword ?? string.Empty
            };
        }

        private static YoutubeLiveStatusResponse CreateStatus(bool success, YoutubeLiveState state, string message, string broadcastId)
        {
            return new YoutubeLiveStatusResponse
            {
                success = success,
                state = state.ToString(),
                message = message ?? string.Empty,
                broadcastId = broadcastId ?? string.Empty,
                utcTime = DateTime.UtcNow.ToString("O")
            };
        }

        private YoutubeLiveState GetState()
        {
            lock (_stateLock)
            {
                return _state;
            }
        }

        /// <summary>
        /// 상태 확인과 전환을 한 번에 수행 (동시에 같은 요청이 들어와도 하나만 접수)
        /// </summary>
        private bool TryBeginTransition(
            Func<YoutubeLiveState, bool> canBegin,
            YoutubeLiveState nextState,
            string message,
            string rejectMessage,
            bool clearPrepared,
            out YoutubeLiveStatusResponse rejected)
        {
            rejected = null;
            lock (_stateLock)
            {
                if (canBegin(_state) == false)
                {
                    rejected = CreateStatus(false, _state, rejectMessage, _prepared?.BroadcastId);
                    return false;
                }
                if (clearPrepared)
                {
                    _prepared = null;
                }
                _state = nextState;
                _message = message;
            }

            lock (_notifyLock)
            {
                _onStateChanged.OnNext(nextState);
            }
            return true;
        }

        private void SetStatus(YoutubeLiveState state, string message)
        {
            bool isChanged;
            lock (_stateLock)
            {
                isChanged = _state != state;
                _state = state;
                _message = message ?? string.Empty;
            }

            if (isChanged)
            {
                lock (_notifyLock)
                {
                    _onStateChanged.OnNext(state);
                }
            }
        }

        #region Refresh Token 암호화

        /// <summary>
        /// 저장된 Refresh Token 을 복호화해서 반환 (없거나 복호화 실패 시 빈 문자열)
        /// </summary>
        /// <remarks>
        /// 이전 버전에서 평문으로 저장한 값은 그대로 사용하고, 암호화해서 다시 저장한다.
        /// </remarks>
        private string LoadRefreshToken()
        {
            string stored = _youtubeCredentialDomain.LoadRefreshToken();
            if (string.IsNullOrWhiteSpace(stored))
            {
                return string.Empty;
            }

            // 이전 버전의 평문 → 암호화해서 다시 저장
            if (stored.StartsWith(EncryptedTokenPrefix, StringComparison.Ordinal) == false)
            {
                if (SaveRefreshToken(stored))
                {
                    EditorLog("평문으로 저장된 Refresh Token을 암호화해서 다시 저장했습니다.");
                }
                return stored;
            }

            string cryptoKey = _cryptoKeySettingDomain.CryptoKey;
            if (string.IsNullOrWhiteSpace(cryptoKey))
            {
                PublishMessage("Crypto Key가 비어 있어 저장된 YouTube 인증 정보를 읽을 수 없습니다.");
                return string.Empty;
            }

            try
            {
                return _cryptoProcessDomain.ConvertDecryptedString(stored.Substring(EncryptedTokenPrefix.Length), cryptoKey) ?? string.Empty;
            }
            catch (Exception exception)
            {
                // Crypto Key 가 바뀐 경우 등 → 브라우저 인증으로 다시 발급
                PublishMessage("저장된 YouTube 인증 정보를 복호화하지 못했습니다.");
                EditorLog($"Refresh Token 복호화 실패: {exception.GetType().Name}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Refresh Token 을 암호화해서 저장 (Crypto Key 가 없으면 저장하지 않음)
        /// </summary>
        private bool SaveRefreshToken(string refreshToken)
        {
            string cryptoKey = _cryptoKeySettingDomain.CryptoKey;
            if (string.IsNullOrWhiteSpace(cryptoKey))
            {
                return false;
            }

            try
            {
                string encrypted = _cryptoProcessDomain.ConvertEncryptedString(refreshToken, cryptoKey);
                return _youtubeCredentialDomain.SaveRefreshToken(EncryptedTokenPrefix + encrypted);
            }
            catch (Exception exception)
            {
                EditorLog($"Refresh Token 암호화 실패: {exception.GetType().Name}");
                return false;
            }
        }

        #endregion

        private void PublishMessage(string message)
        {
            lock (_notifyLock)
            {
                _onSystemMessageChanged.OnNext(message);
            }
        }

        /// <summary>
        /// 민감할 수 있는 상세 정보 로그 (에디터에서만 출력, 빌드에서는 호출 자체가 제거됨)
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private static void EditorLog(string message)
        {
            Debug.Log($"[OBS Agent] {message}");
        }
    }
}
#endif
