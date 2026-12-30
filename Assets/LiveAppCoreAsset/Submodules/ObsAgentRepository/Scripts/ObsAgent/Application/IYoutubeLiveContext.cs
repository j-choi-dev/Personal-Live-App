#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using System;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// YouTube 방송 상태 머신 (준비 · 시작 · 종료) 과 /api/youtube/* 요청 처리를 담당하는 Application
    /// </summary>
    /// <remarks>
    /// Begin~ 함수는 요청을 접수한 즉시 현재 상태를 반환하고, 실제 처리는 백그라운드에서 진행.
    /// 진행 상황은 GetStatus / OnStateChanged 로 확인.
    /// </remarks>
    public interface IYoutubeLiveContext
    {
        /// <summary>
        /// 화면 표시용 메시지 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }

        /// <summary>
        /// 방송 상태 변경 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<YoutubeLiveState> OnStateChanged { get; }

        /// <summary>
        /// 현재 방송 상태
        /// </summary>
        YoutubeLiveStatusResponse GetStatus();

        /// <summary>
        /// 방송 준비 시작 (Stream 조회 → OBS 출력 설정 → Broadcast 생성 · 연결)
        /// </summary>
        /// <param name="request">제목 · 해상도 · Stream Key</param>
        /// <returns>접수 결과 (요청 검증 실패 / 상태 불일치 시 success = false)</returns>
        YoutubeLiveStatusResponse BeginPrepare( YoutubeLivePrepareRequest request );

        /// <summary>
        /// 방송 시작 (OBS 송출 → Stream 활성 대기 → LIVE 전환)
        /// </summary>
        /// <returns>접수 결과</returns>
        YoutubeLiveStatusResponse BeginStart();

        /// <summary>
        /// 방송 종료 (OBS 송출 중지 → Broadcast 완료 처리)
        /// </summary>
        /// <returns>접수 결과</returns>
        YoutubeLiveStatusResponse BeginStop();
    }
}
#endif
