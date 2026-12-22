using System;
using StudioNetworkSDK.Domain;

namespace StudioResourceSDK.Domain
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
        /// <summary>
        /// 리소스 오브젝트의 고유한 ID, 한 번 설정하면 변경 못하도록 할 것
        /// </summary>
        string ID { get; } 

        /// <summary>
        /// 씬에 로드된 오브젝트 활성화 상태
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// 현재 리소스 오브젝트의 표시 모드
        /// </summary>
        /// <remarks>
        /// TODO @OH 26.12.22 해당 부분에 구현은 추후 카메라 컬링 작업 시 진행할 예정 
        /// </remarks>
        ResourceDisplayMode DisplayMode { get; }

        /// <summary>
        /// 해당 리소스 오브젝트를 다운로드한 스테이징 서버
        /// </summary>
        ServerType Server { get; }

        /// <summary>
        /// IsActive 값이 실제로 바뀌었을 때만 발행
        /// </summary>
        IObservable<bool> OnActiveChanged { get; }

        /// <summary>
        /// 표시 모드가 실제로 바꼈을 때만 이벤트 발행
        /// </summary>
        /// <remarks>
        /// TODO @OH 26.12.22 해당 부분에 구현은 추후 카메라 컬링 작업 시 진행할 예정 
        /// </remarks>
        IObservable<ResourceDisplayMode> OnDisplayModeChanged { get; }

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
        /// 리소스는 초기화 단계를 거친다는 정의 용도인 것인지, 외부에서 호출할 계획이 없다면 인터페이스에서 삭제할 지 고려해볼 것 
        void Init();

        /// <summary>
        /// 씬에 로드된 오브젝트 활성화 상태 변경 
        /// </summary>
        void SetActive(bool isActive);


        /// <summary>
        /// 표시 모드 변경
        /// </summary>
        /// <remarks>
        /// TODO @OH 26.12.22 해당 부분에 구현은 추후 카메라 컬링 작업 시 진행할 예정 
        /// 구현 시 Cubism의 커스텀 렌더 패스에 Culling Mask가 적용되는 지와 Background가 layer 컬링이 적용되는 지 체크 
        /// </remarks>
        void SetDisplayMode(ResourceDisplayMode mode);

        /// <summary>
        /// 로드 직후 Loader가 한 번만 호출하고 이미 설정되었으면 무시
        /// </summary>
        void SetServer(ServerType server);
    }
}
