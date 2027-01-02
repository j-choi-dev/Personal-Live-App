#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// Agent 설정 (초기화 · 적용 · Token 재생성 · youtubeAuth.bin 로드 · 연결 정보) 을 담당하는 Application
    /// </summary>
    public interface IAgentConfigContext
    {
        /// <summary>
        /// 화면 표시용 메시지 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }

        /// <summary>
        /// 설정 변경 통지 (복사본)
        /// </summary>
        IObservable<ObsAgentConfiguration> OnConfigChanged { get; }

        /// <summary>
        /// 현재 설정 (복사본)
        /// </summary>
        ObsAgentConfiguration Current { get; }

        /// <summary>
        /// 저장된 설정 로드 · 기본값 보정 · Token 확인 · youtubeAuth.bin 로드
        /// </summary>
        /// <remarks>
        /// youtubeAuth.bin 로드 실패는 YouTube 기능만 사용할 수 없을 뿐이므로 실패로 반환하지 않고 메시지로 통지.
        /// 메인 스레드에서 호출. (StreamingAssets 경로 사용)
        /// </remarks>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> InitializeAsync();

        /// <summary>
        /// 사용자 입력값을 검증하여 설정에 반영하고 저장
        /// </summary>
        /// <param name="setting">사용자 입력값</param>
        /// <returns>처리 결과 (실패 시 사유)</returns>
        ObsCommandResult ApplySetting(ObsAgentSettingValue setting);

        /// <summary>
        /// Agent Token 재생성 및 저장 (실행 중인 서버에도 즉시 반영)
        /// </summary>
        /// <returns>처리 결과</returns>
        ObsCommandResult RegenerateToken();

        /// <summary>
        /// 다른 기기에서 접속할 Agent Endpoint
        /// </summary>
        string GetEndpoint();

        /// <summary>
        /// 같은 PC 안에서 접속할 Agent Endpoint (Loopback)
        /// </summary>
        string GetLocalEndpoint();

        /// <summary>
        /// 클립보드 복사용 연결 정보 문자열 (Endpoint + Agent Token)
        /// </summary>
        /// <returns>연결 정보 (실패 시 빈 문자열)</returns>
        string CreateConnectionInfoText();
    }
}
#endif
