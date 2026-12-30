using Cysharp.Threading.Tasks;
using StudioRendererSDK.Domain;
using System;

namespace LiveAppUI.Model
{
    /// <summary>
    /// OBS Agent exe 의 서버 / 연결 정보 / 메시지 Model
    /// </summary>
    /// <remarks>
    /// 모든 통지는 메인 스레드에서 발생.
    /// </remarks>
    public interface IObsAgentServerModel
    {
        /// <summary>
        /// Agent 전체 (설정 · 서버 · OBS · YouTube · WebRTC) 의 메시지
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }

        /// <summary>
        /// 서버 실행 상태 변경
        /// </summary>
        IObservable<bool> OnServerRunningChanged { get; }

        /// <summary>
        /// Agent Token 변경
        /// </summary>
        IObservable<string> OnAgentTokenChanged { get; }

        bool IsServerRunning { get; }
        bool IsObsRunning { get; }

        /// <summary>
        /// 다른 기기에서 접속할 Agent Endpoint
        /// </summary>
        string Endpoint { get; }

        /// <summary>
        /// 현재 Agent Token
        /// </summary>
        string AgentToken { get; }

        /// <summary>
        /// youtubeAuth.bin 에서 읽은 YouTube OAuth Client ID (로드 실패 시 빈 문자열)
        /// </summary>
        string YoutubeOAuthClientId { get; }

        /// <summary>
        /// 설정 초기화 후 서버 시작
        /// </summary>
        UniTask<ObsAgentSettingResult> InitializeAsync();

        /// <summary>
        /// 현재 설정으로 서버 재시작
        /// </summary>
        ObsAgentSettingResult RestartServer();

        /// <summary>
        /// OBS WebSocket 연결 테스트
        /// </summary>
        UniTask<ObsAgentSettingResult> TestObsConnectionAsync();

        /// <summary>
        /// 클립보드 복사용 연결 정보 (실패 시 빈 문자열)
        /// </summary>
        string CreateConnectionInfoText();
    }
}
