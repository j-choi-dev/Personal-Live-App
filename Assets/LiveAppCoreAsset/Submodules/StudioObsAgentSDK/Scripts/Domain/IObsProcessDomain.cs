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
        /// 현재 플랫폼의 기본 OBS 실행 파일 경로
        /// </summary>
        /// <returns>기본 설치 경로 (실제 설치 여부와 관계없이 반환. 입력칸 기본값 용도)</returns>
        string FindDefaultExecutablePath();

        /// <summary>
        /// 사용자가 입력한 경로를 실제 실행 파일 경로로 변환 (macOS 는 OBS.app 번들 경로도 허용)
        /// </summary>
        /// <param name="inputPath">입력 경로</param>
        /// <returns>실행 파일 경로 (변환할 수 없으면 빈 문자열)</returns>
        string ResolveExecutablePath(string inputPath);

        /// <summary>
        /// OBS 프로세스 실행 (실행 파일 존재 확인 포함)
        /// </summary>
        /// <param name="launch">실행 파일 경로와 실행 인자</param>
        /// <param name="cancellationToken">취소 Token</param>
        /// <returns>처리 결과 (실패 시 사유)</returns>
        Task<ObsCommandResult> LaunchAsync(ObsLaunchValue launch, CancellationToken cancellationToken);
    }
}
#endif
