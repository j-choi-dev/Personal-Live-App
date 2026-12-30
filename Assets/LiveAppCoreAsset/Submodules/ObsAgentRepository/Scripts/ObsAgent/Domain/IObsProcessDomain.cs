#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System.Threading;
using System.Threading.Tasks;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// OBS 실행 파일 탐색 / 실행 / 실행 여부 확인을 담당하는 Interface
    /// </summary>
    public interface IObsProcessDomain
    {
        /// <summary>
        /// OBS 프로세스 실행 여부
        /// </summary>
        bool IsRunning();

        /// <summary>
        /// 현재 플랫폼의 기본 설치 경로에서 OBS 실행 파일 탐색
        /// </summary>
        /// <returns>찾은 실행 파일 경로 (없으면 빈 문자열)</returns>
        string FindDefaultExecutablePath();

        /// <summary>
        /// 사용자가 입력한 경로를 실제 실행 파일 경로로 변환 (macOS 는 OBS.app 번들 경로도 허용)
        /// </summary>
        /// <param name="inputPath">입력 경로</param>
        /// <returns>실행 파일 경로 (변환할 수 없으면 빈 문자열)</returns>
        string ResolveExecutablePath( string inputPath );

        /// <summary>
        /// OBS 프로세스 실행
        /// </summary>
        /// <param name="executablePath">ResolveExecutablePath 로 변환한 실행 파일 경로</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>프로세스 시작 성공 여부</returns>
        Task<bool> LaunchAsync( string executablePath, CancellationToken cancellationToken );
    }
}
#endif
