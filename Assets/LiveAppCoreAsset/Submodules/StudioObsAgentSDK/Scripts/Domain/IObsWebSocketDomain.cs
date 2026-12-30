#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System;
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// OBS WebSocket 명령 처리를 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// 각 함수는 연결 → 요청 → 연결 종료까지 한 번에 처리하며, 동시에 호출되어도 순서대로 하나씩 실행됨.
    /// </remarks>
    public interface IObsWebSocketDomain
    {
        /// <summary>
        /// OBS WebSocket 서버가 연결을 받을 수 있을 때까지 대기
        /// </summary>
        /// <param name="connection">접속 정보</param>
        /// <param name="timeout">최대 대기 시간</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> WaitUntilReadyAsync( ObsConnectionValue connection, TimeSpan timeout, CancellationToken cancellationToken );

        /// <summary>
        /// 인자가 없는 요청 전송 (연결 테스트, 송출/녹화 시작·종료)
        /// </summary>
        /// <param name="connection">접속 정보</param>
        /// <param name="requestType">요청 종류</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> RequestAsync( ObsConnectionValue connection, ObsRequestType requestType, CancellationToken cancellationToken );

        /// <summary>
        /// 현재 Program 장면 변경
        /// </summary>
        /// <param name="connection">접속 정보</param>
        /// <param name="sceneName">장면 이름</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> SetCurrentSceneAsync( ObsConnectionValue connection, string sceneName, CancellationToken cancellationToken );

        /// <summary>
        /// YouTube 송출용 출력 설정 적용 (해상도 / 송출 서버·Key / Receiver 소스 배치)
        /// </summary>
        /// <param name="connection">접속 정보</param>
        /// <param name="output">출력 설정값</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과</returns>
        Task<ObsCommandResult> ApplyYoutubeOutputAsync( ObsConnectionValue connection, ObsYoutubeOutputValue output, CancellationToken cancellationToken );
    }
}
#endif
