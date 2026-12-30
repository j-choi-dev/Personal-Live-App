#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// OBS Agent 설정의 현재값 보관과 파일 저장/로드를 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// 여러 Context 가 같은 설정을 참조하므로, 현재값은 이 Domain 의 구현체가 보관.
    /// </remarks>
    public interface IObsAgentConfigDomain
    {
        /// <summary>
        /// 현재 설정
        /// </summary>
        ObsAgentConfiguration Current { get; }

        /// <summary>
        /// 설정 파일을 읽어 현재값으로 반영
        /// </summary>
        /// <returns>읽은 설정 (파일이 없거나 읽기 실패 시 기본값)</returns>
        ObsAgentConfiguration Load();

        /// <summary>
        /// 설정을 현재값으로 반영하고 파일에 저장
        /// </summary>
        /// <param name="config">저장할 설정</param>
        /// <returns>저장 성공 여부</returns>
        bool Save( ObsAgentConfiguration config );
    }
}
#endif
