#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// OBS 실행 · 연결 테스트 · 송출 · 녹화와 /health, /api/obs/* 요청 처리를 담당
    /// </summary>
    public interface IObsControlContext
    {
        /// <summary>
        /// 화면 표시용 메시지 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }

        /// <summary>
        /// OBS 실행 여부
        /// </summary>
        bool IsObsRunning { get; }

        /// <summary>
        /// OBS 실행 (이미 실행 중이면 연결만 확인) 후 설정에 따른 초기 명령 적용
        /// </summary>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> LaunchObsAsync( CancellationToken cancellationToken );

        /// <summary>
        /// OBS 명령 실행 (연결 테스트 / 송출 / 녹화)
        /// </summary>
        /// <param name="requestType">명령 종류</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> RequestAsync( ObsRequestType requestType, CancellationToken cancellationToken );
    }
}
#endif
