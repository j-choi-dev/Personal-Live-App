using Cysharp.Threading.Tasks;
using System;

namespace StudioRendererSDK.Domain
{
    /// <summary>
    /// 내장 OBS Agent 설정(OBS 경로 / WebSocket 비밀번호 / Scene / Source, Agent Token) 관리 Interface
    /// </summary>
    public interface IObsAgentSettingDomain
    {
        /// <summary>
        /// 현재 빌드에서 설정 기능을 사용할 수 있는지 (LIVEAPP_STANDALONE 에서만 true)
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// 설정값 변경 통지 (구독 시점에 현재 값을 1회 통지)
        /// </summary>
        IObservable<ObsAgentSettingData> OnSettingChanged { get; }

        /// <summary>
        /// 설정값 검증 후 저장
        /// </summary>
        ObsAgentSettingResult ApplySetting(ObsAgentSettingData data);

        /// <summary>
        /// Agent Token 재생성
        /// </summary>
        ObsAgentSettingResult RegenerateAgentToken();

        /// <summary>
        /// 저장된 경로의 OBS 실행
        /// </summary>
        UniTask<ObsAgentSettingResult> LaunchObsProcess();
    }
}
