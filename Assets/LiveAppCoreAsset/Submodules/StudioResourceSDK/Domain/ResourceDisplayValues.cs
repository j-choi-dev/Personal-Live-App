namespace StudioResourceSDK.Domain
{
    /// <summary>
    /// 리소스의 카메라 컬링모드 정의 enum 
    /// </summary>
    /// <remarks>
    /// Inspector UI의 Show filter 드롭다운과 같아야 함 @OH 26.12.22
    /// </remarks>
    public enum ResourceDisplayMode
    {
        Show,       //모든 카메라에 출력
        Preview,    //미리 보기용 카메라에만 출력 
        Hide,       //모든 카메라에 출력x
    }
}
