
namespace StudioCommonSDK.Domain
{
    /// <summary>
    /// 씬에 로드되는 리소스 오브젝트의 최상위 추상화 인터페이스
    /// </summary>
    /// <remarks>
    /// 타입 구분은 자식인 ICharacter, IProp, IBackground에서 담당
    /// </remarks>
    public interface IResourceObject
    {
        string ID { get; } 
        void SetID(string id);
        void Init();
    }
}
