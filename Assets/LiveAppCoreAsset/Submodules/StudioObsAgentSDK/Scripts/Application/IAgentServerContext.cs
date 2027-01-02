#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// Agent HTTP 서버 시작 / 재시작 / 정지와 공통 오류 응답 (401 / 404 / 405) 을 담당.
    /// </summary>
    public interface IAgentServerContext
    {
        /// <summary>
        /// 화면 표시용 메시지 통지 (Thread Pool 에서 발생할 수 있음)
        /// </summary>
        IObservable<string> OnSystemMessageChanged { get; }

        /// <summary>
        /// 서버 실행 상태 변경 통지
        /// </summary>
        IObservable<bool> OnRunningChanged { get; }

        /// <summary>
        /// 서버 실행 여부
        /// </summary>
        bool IsRunning { get; }

        /// <summary>
        /// 현재 설정으로 서버 시작 (실행 중이면 정지 후 다시 시작)
        /// </summary>
        /// <param name="scope">접속 허용 범위 (설정의 allowLanClients 가 false 면 항상 LocalOnly)</param>
        /// <returns>처리 결과</returns>
        ObsCommandResult StartOrRestart(AgentServerScope scope);

        /// <summary>
        /// 서버 정지
        /// </summary>
        void Stop();
    }
}
#endif
