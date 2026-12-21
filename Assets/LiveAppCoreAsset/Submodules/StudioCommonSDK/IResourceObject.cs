
namespace StudioCommonSDK.Domain
{
    /// <summary>
    /// 리소스 오브젝트가 무엇인지 정의하는 최상위 추상화 인터페이스
    /// </summary>
    /// <remarks>
    /// 타입 구분은 자식인 ICharacter, IProp, IBackground에서 담당
    /// </remarks>
    /// @OH 리팩토링 검토 요소 26.12.21
    /// ResourceType Type 추가할 지
    /// 그렇다면 해당 enum을 common으로 옮길 지
    public interface IResourceObject
    {
        string ID { get; } 

        /// <summary>
        /// 로드 직후 생성하는 쪽이 한 번만 호출하고 이미 ID가 있으면 무시
        /// </summary>
        /// <remarks>
        /// ID는 list, inspector, remove에서 리소스를 구분하는 기준이라서 도중에 바뀌면 안 됨
        /// 그럼에도 바꿔야 한다면 명시 및 별도 검증 및 경로 로직 추가할 것 @OH 26.12.21
        /// </remarks>
        void SetID(string id);

        /// <summary>
        /// 리소스 오브젝트 초기화 세팅
        /// </summary>
        /// @OH 리팩토링 요소 26.12.21
        /// 현재 외부에서 해당 인터페이스를 호출하는 곳이 없고 각 infra의 내부 start,awake에서 호출하는 중
        /// 리소스는 초기화 단계를 거친다는 정의 용도인지, 외부에서 호출할 계획이 없다면 인터페이스에서 삭제할 지
        void Init();
    }
}
