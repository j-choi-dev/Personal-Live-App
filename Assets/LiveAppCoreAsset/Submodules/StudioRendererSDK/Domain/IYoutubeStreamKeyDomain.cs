namespace StudioRendererSDK.Domain
{
    /// <summary>
    /// YouTube Stream Key 저장소
    /// </summary>
    /// <remarks>
    /// 마지막으로 입력한 Stream Key 를 다음 실행 시 다시 채우기 위해 사용.
    /// Stream Key 값은 로그에 남기지 않는다.
    /// </remarks>
    public interface IYoutubeStreamKeyDomain
    {
        /// <summary>
        /// 저장된 Stream Key (없으면 빈 문자열)
        /// </summary>
        string Load();

        /// <summary>
        /// Stream Key 저장
        /// </summary>
        void Save( string streamKey );
    }
}
