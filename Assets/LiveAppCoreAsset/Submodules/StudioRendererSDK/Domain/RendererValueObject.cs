using System;

namespace StudioRendererSDK.Domain
{
    [Serializable]
    public sealed class AgentApiResponse
    {
        public bool success;
        public string message;
        public bool obsRunning;
        public bool launched;
        public string utcTime; public static AgentApiResponse Ok( string message, bool obsRunning, bool launched = false )
        {
            return new AgentApiResponse
            {
                success = true,
                message = message,
                obsRunning = obsRunning,
                launched = launched,
                utcTime = DateTime.UtcNow.ToString( "O" )
            };
        }

        public static AgentApiResponse Error( string message, bool obsRunning )
        {
            return new AgentApiResponse
            {
                success = false,
                message = message,
                obsRunning = obsRunning,
                launched = false,
                utcTime = DateTime.UtcNow.ToString( "O" )
            };
        }
    }

    [Serializable]
    public sealed class VideoSessionRequest
    {
        public string sessionId;
    }

    [Serializable]
    public sealed class VideoSessionDescriptionRequest
    {
        public string sessionId;
        public string type;
        public string sdp;
    }

    [Serializable]
    public sealed class VideoSessionDescriptionResponse
    {
        public bool success;
        public string message;
        public bool hasValue;

        public string sessionId;
        public string type;
        public string sdp;
    }
    /// <summary>
    /// 내장 OBS Agent의 OBS 연결 설정값
    /// </summary>
    [Serializable]
    public sealed class ObsAgentSettingData
    {
        /// <summary>OBS 실행 파일 경로 (obs64.exe)</summary>
        public string obsExecutablePath;
        /// <summary>OBS WebSocket 비밀번호</summary>
        public string obsWebSocketPassword;
        /// <summary>YouTube 방송에 사용할 OBS Scene 이름</summary>
        public string obsSceneName;
        /// <summary>영상 수신용 OBS Browser Source 이름</summary>
        public string obsSourceName;
    }

    /// <summary>
    /// OBS Agent 설정 관련 처리 결과
    /// </summary>
    public sealed class ObsAgentSettingResult
    {
        public bool success;
        public string message;

        public static ObsAgentSettingResult Ok(string message)
            => new ObsAgentSettingResult { success = true, message = message ?? string.Empty };

        public static ObsAgentSettingResult Fail(string message)
            => new ObsAgentSettingResult { success = false, message = message ?? string.Empty };
    }
}