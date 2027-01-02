using StudioRendererSDK.Domain;
using System;
using UniRx;

namespace StudioRendererSDK.Application
{
    /// <summary>
    /// YouTube Stream Key 의 로드 · 저장을 담당하는 Application
    /// </summary>
    public sealed class YoutubeStreamKeyContext : IYoutubeStreamKeyContext, IDisposable
    {
        private readonly IYoutubeStreamKeyDomain _youtubeStreamKeyDomain;
        private readonly ReplaySubject<string> _onStreamKeyChanged = new ReplaySubject<string>( 1 );

        public IObservable<string> OnStreamKeyChanged => _onStreamKeyChanged;

        public YoutubeStreamKeyContext( IYoutubeStreamKeyDomain youtubeStreamKeyDomain )
        {
            _youtubeStreamKeyDomain = youtubeStreamKeyDomain;
            _onStreamKeyChanged.OnNext( _youtubeStreamKeyDomain.Load() );
        }

        public void Save( string streamKey )
        {
            string key = streamKey?.Trim() ?? string.Empty;
            if( string.IsNullOrEmpty( key ) )
            {
                return;
            }
            _youtubeStreamKeyDomain.Save( key );
            _onStreamKeyChanged.OnNext( key );
        }

        public void Dispose()
        {
            _onStreamKeyChanged.OnCompleted();
            _onStreamKeyChanged.Dispose();
        }
    }
}
