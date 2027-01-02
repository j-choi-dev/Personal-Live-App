#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System;
using System.Collections.Generic;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// OBS Agent 고정값
    /// </summary>
    public static class ObsAgentConstValue
    {
        public const int AgentPort = 7443;
        public const int AgentTokenLength = 8;

        public const string ObsWebSocketHost = "127.0.0.1";
        public const int ObsWebSocketPort = 4455;
        public const int ObsReadyTimeoutSeconds = 20;

        public const string AuthFileName = "youtubeAuth.bin";
        public const string ConfigFileName = "obs-agent-config.json";

        public const string DefaultObsSceneName = "YouTubeLive";
        public const string DefaultObsSourceName = "OBS Receiver";
        public const string DefaultPrivacyStatus = "unlisted";

        public const int YoutubeWaitTimeoutSeconds = 60;
        public const int YoutubeTitleMaxLength = 100;

        public const int MaxSessionIdLength = 128;

        // OBS WebSocket 명령 시간 제한 (초)
        public const int ObsCommandTimeoutSeconds = 10;
        public const int ObsYoutubeOutputTimeoutSeconds = 15;

        // YouTube 송출 시 OBS 출력 프레임레이트 (30 / 1 = 30fps)
        public const int ObsOutputFpsNumerator = 30;
        public const int ObsOutputFpsDenominator = 1;

        // HTTP 요청을 통지한 뒤 Context 의 응답을 기다리는 최대 시간 (초)
        public const int AgentResponseTimeoutSeconds = 60;

        // Access Token 만료 직전에 미리 재발급하는 여유 시간 (분)
        public const int AccessTokenRefreshMarginMinutes = 1;
    }

    #region Configuration

    /// <summary>
    /// obs-agent-config.json 저장 데이터
    /// </summary>
    /// <remarks>
    /// 이미 저장된 설정 파일과 호환되도록 필드 이름과 기본값은 기존 ObsAgent.ObsAgentConfiguration 과 동일하게 유지.
    /// </remarks>
    [Serializable]
    public sealed class ObsAgentConfiguration
    {
        // Agent HTTP Server
        public int listenPort = ObsAgentConstValue.AgentPort;
        public bool allowLanClients = true;
        public bool autoStartServer = true;
        public string agentToken = string.Empty;

        // OBS Process
        public string obsExecutablePath = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";
        public string profileName = string.Empty;
        public string sceneCollectionName = string.Empty;
        public string defaultSceneName = string.Empty;
        public bool minimizeToTray = true;

        // OBS WebSocket
        public int obsWebSocketPort = ObsAgentConstValue.ObsWebSocketPort;
        public string obsWebSocketPassword = string.Empty;

        // After New OBS Launch
        public bool setSceneAfterLaunch = true;
        public bool startRecordingAfterLaunch;
        public bool startStreamingAfterLaunch;

        // YouTube
        public string youtubeOAuthClientId = string.Empty;
        public string youtubeOAuthClientSecret = string.Empty;
        public string youtubeObsSceneName = ObsAgentConstValue.DefaultObsSceneName;
        public string youtubeObsSourceName = ObsAgentConstValue.DefaultObsSourceName;
        public string youtubePrivacyStatus = ObsAgentConstValue.DefaultPrivacyStatus;

        public ObsAgentConfiguration Clone()
        {
            return new ObsAgentConfiguration
            {
                listenPort = listenPort,
                allowLanClients = allowLanClients,
                autoStartServer = autoStartServer,
                agentToken = agentToken,

                obsExecutablePath = obsExecutablePath,
                profileName = profileName,
                sceneCollectionName = sceneCollectionName,
                defaultSceneName = defaultSceneName,
                minimizeToTray = minimizeToTray,

                obsWebSocketPort = obsWebSocketPort,
                obsWebSocketPassword = obsWebSocketPassword,

                setSceneAfterLaunch = setSceneAfterLaunch,
                startRecordingAfterLaunch = startRecordingAfterLaunch,
                startStreamingAfterLaunch = startStreamingAfterLaunch,

                youtubeOAuthClientId = youtubeOAuthClientId,
                youtubeOAuthClientSecret = youtubeOAuthClientSecret,

                youtubeObsSceneName = youtubeObsSceneName,
                youtubeObsSourceName = youtubeObsSourceName,

                youtubePrivacyStatus = youtubePrivacyStatus,
            };
        }
    }

    /// <summary>
    /// 사용자가 입력한 OBS Agent 설정값 (검증 전)
    /// </summary>
    public sealed class ObsAgentSettingValue
    {
        public string obsExecutablePath;
        public string obsWebSocketPassword;
        public string agentToken;
        public string obsSceneName;
        public string obsSourceName;
    }

    #endregion

    #region YouTube

    /// <summary>
    /// youtubeAuth.bin 복호화 JSON 의 최상위 구조 ({"installed": {...}})
    /// </summary>
    [Serializable]
    public sealed class ObsAgentAuthFileValue
    {
        public ObsAgentAuthValue installed;
    }

    /// <summary>
    /// youtubeAuth.bin 복호화 JSON 의 installed 항목 (Google OAuth Desktop Client)
    /// </summary>
    [Serializable]
    public sealed class ObsAgentAuthValue
    {
        public string client_id;
        public string project_id;

        public string auth_uri;
        public string token_uri;

        public string auth_provider_x509_cert_url;

        public string client_secret;

        public string[] redirect_uris;
    }

    /// <summary>
    /// 검증이 끝난 YouTube OAuth Client 정보
    /// </summary>
    public sealed class YoutubeClientValue
    {
        public string ClientId;
        public string ClientSecret;
    }

    /// <summary>
    /// OAuth 인증 / Refresh 결과
    /// </summary>
    public sealed class YoutubeOAuthTokenValue
    {
        public string AccessToken;

        /// <summary>
        /// 새로 발급된 경우에만 값이 존재 (Refresh 응답에는 보통 없음)
        /// </summary>
        public string RefreshToken;

        public DateTime ExpiresUtc;
    }

    /// <summary>
    /// Stream Key 로 찾은 YouTube Live Stream 정보
    /// </summary>
    public sealed class YoutubeStreamValue
    {
        public string StreamId;
        public string RtmpsIngestionAddress;
    }

    /// <summary>
    /// 방송 준비(Prepare)가 끝난 세션 정보
    /// </summary>
    public sealed class YoutubePreparedSessionValue
    {
        public string BroadcastId;
        public string StreamId;
        public string Title;

        public int Width;
        public int Height;
    }

    /// <summary>
    /// YouTube 방송 상태
    /// </summary>
    /// <remarks>
    /// iPhone 클라이언트가 YoutubeLiveStatusResponse.state 를 문자열로 비교하므로 철자를 변경하지 않는다.
    /// </remarks>
    public enum YoutubeLiveState
    {
        IDLE,
        PREPARING,
        READY,
        STARTING,
        LIVE,
        STOPPING,
        FAILED
    }

    /// <summary>
    /// YouTube Broadcast 전환 대상
    /// </summary>
    public enum YoutubeTransitionType
    {
        Live,
        Complete
    }

    /// <summary>
    /// 저장된 Refresh Token 을 Google 이 거부한 경우 (invalid_grant : 취소 / 만료)
    /// </summary>
    /// <remarks>
    /// 다시 시도해도 성공할 수 없으므로 브라우저 인증이 필요하다는 신호.
    /// 통신 오류 등 다른 실패와 구분하기 위해 사용.
    /// </remarks>
    public sealed class YoutubeRefreshTokenRejectedException : Exception
    {
        public YoutubeRefreshTokenRejectedException(string message)
            : base(message)
        {
        }
    }

    #endregion

    #region OBS

    /// <summary>
    /// OBS WebSocket 접속 정보
    /// </summary>
    public sealed class ObsConnectionValue
    {
        public string Host;
        public int Port;
        public string Password;
    }

    /// <summary>
    /// OBS 프로세스 실행 설정값
    /// </summary>
    public sealed class ObsLaunchValue
    {
        public string ExecutablePath;

        // 값이 비어 있으면 실행 인자에 포함하지 않음
        public string ProfileName;
        public string SceneCollectionName;
        public string DefaultSceneName;

        public bool MinimizeToTray;
    }

    /// <summary>
    /// 인자 없이 보내는 OBS WebSocket 요청
    /// </summary>
    public enum ObsRequestType
    {
        GetVersion,
        StartStream,
        StopStream,
        StartRecord,
        StopRecord
    }

    /// <summary>
    /// OBS 명령 처리 결과
    /// </summary>
    public sealed class ObsCommandResult
    {
        public bool IsSuccess { get; private set; }
        public string Message { get; private set; }

        public static ObsCommandResult Ok(string message)
            => new ObsCommandResult { IsSuccess = true, Message = message ?? string.Empty };

        public static ObsCommandResult Fail(string message)
            => new ObsCommandResult { IsSuccess = false, Message = message ?? string.Empty };
    }

    /// <summary>
    /// YouTube 송출용 OBS 출력 설정값
    /// </summary>
    public sealed class ObsYoutubeOutputValue
    {
        public int Width;
        public int Height;

        public string SceneName;
        public string SourceName;

        public string RtmpsUrl;
        public string StreamKey;
    }

    #endregion

    #region HTTP Server

    /// <summary>
    /// Agent HTTP 서버 시작 설정값
    /// </summary>
    public sealed class AgentServerValue
    {
        public int Port;

        /// <summary>
        /// true : 127.0.0.1 에서만 수신 / false : LAN 전체에서 수신 (iPhone 접속용)
        /// </summary>
        public bool BindLoopbackOnly;

        public string AccessToken;
    }

    /// <summary>
    /// Agent HTTP 서버의 접속 허용 범위
    /// </summary>
    public enum AgentServerScope
    {
        /// <summary>
        /// LAN 전체에서 수신 (Agent exe : iPhone 등 다른 기기에서 접속)
        /// </summary>
        Lan,

        /// <summary>
        /// 같은 PC (127.0.0.1) 에서만 수신 (본 앱 STANDALONE)
        /// </summary>
        LocalOnly
    }

    /// <summary>
    /// HTTP 서버가 판별한 요청 경로
    /// </summary>
    public enum AgentApiRoute
    {
        // 서버가 판별한 오류 (응답은 Context 가 작성)
        Unauthorized,
        NotFound,
        MethodNotAllowed,

        // 인증 불필요
        Health,
        Receiver,

        // YouTube
        YoutubePrepare,
        YoutubeStart,
        YoutubeStop,
        YoutubeStatus,

        // WebRTC Signaling
        VideoReset,
        VideoOfferPost,
        VideoOfferGet,
        VideoAnswerPost,
        VideoAnswerGet,

        // OBS
        ObsLaunch,
        ObsTest,
        ObsRecordStart,
        ObsRecordStop,
        ObsStreamStart,
        ObsStreamStop
    }

    /// <summary>
    /// HTTP 서버가 수신한 요청
    /// </summary>
    public sealed class AgentHttpRequestValue
    {
        /// <summary>
        /// 응답 시 IAgentHttpServerDomain.Respond~ 에 전달하는 ID
        /// </summary>
        public string RequestId;

        public AgentApiRoute Route;

        public string Body;
        public IReadOnlyDictionary<string, string> Query;

        public bool IsLoopback;
    }

    #endregion

    #region WebRTC Signaling

    /// <summary>
    /// Offer / Answer 조회 결과
    /// </summary>
    public sealed class VideoSessionValue
    {
        public bool HasValue { get; private set; }
        public string Sdp { get; private set; }
        public DateTime? UpdatedUtc { get; private set; }

        public static VideoSessionValue Empty()
            => new VideoSessionValue { HasValue = false, Sdp = string.Empty, UpdatedUtc = null };

        public static VideoSessionValue Value(string sdp, DateTime? updatedUtc)
            => new VideoSessionValue { HasValue = true, Sdp = sdp, UpdatedUtc = updatedUtc };

        /// <summary>
        /// sessionId 검증 및 정규화 (앞뒤 공백 제거, 영문자·숫자·'-'·'_'·'.' 만 허용)
        /// </summary>
        /// <param name="input">요청에서 받은 sessionId</param>
        /// <param name="normalized">정규화된 sessionId (실패 시 string.empty)</param>
        /// <param name="error">실패 사유 (성공 시 string.empty)</param>
        /// <returns>유효하면 true</returns>
        public static bool TryNormalizeSessionId(string input, out string normalized, out string error)
        {
            normalized = string.Empty;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(input))
            {
                error = "sessionId가 비어 있습니다.";
                return false;
            }

            string value = input.Trim();
            if (value.Length > ObsAgentConstValue.MaxSessionIdLength)
            {
                error = $"sessionId는 {ObsAgentConstValue.MaxSessionIdLength}자를 초과할 수 없습니다.";
                return false;
            }

            foreach (char character in value)
            {
                bool isValid = char.IsLetterOrDigit(character) || character == '-' || character == '_' || character == '.';
                if (isValid == false)
                {
                    error = "sessionId에는 영문자, 숫자, '-', '_', '.'만 사용할 수 있습니다.";
                    return false;
                }
            }

            normalized = value;
            return true;
        }
    }

    #endregion
}
#endif
