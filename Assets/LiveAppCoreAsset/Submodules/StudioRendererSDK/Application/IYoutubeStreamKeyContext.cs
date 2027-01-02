using System;

namespace StudioRendererSDK.Application
{
    /// <summary>
    /// YouTube Stream Key 의 로드 · 저장을 담당하는 Application
    /// </summary>
    public interface IYoutubeStreamKeyContext
    {
        /// <summary>
        /// Stream Key 변경 (구독 시 최근 값을 즉시 통지)
        /// </summary>
        IObservable<string> OnStreamKeyChanged { get; }

        /// <summary>
        /// Stream Key 저장 (빈 값은 저장하지 않음)
        /// </summary>
        void Save( string streamKey );
    }
}
