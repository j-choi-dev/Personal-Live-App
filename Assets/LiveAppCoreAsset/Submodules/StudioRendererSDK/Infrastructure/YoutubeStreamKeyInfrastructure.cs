using LiveApp.Util;
using StudioRendererSDK.Domain;

namespace StudioRendererSDK.Infrastructure
{
    /// <summary>
    /// PlayerPrefs 를 사용한 IYoutubeStreamKeyDomain 구현
    /// </summary>
    public sealed class YoutubeStreamKeyInfrastructure : IYoutubeStreamKeyDomain
    {
        // 기존 HTTP 클라이언트(ObsAgentController)와 같은 키를 사용하여 저장된 값을 이어서 사용
        private const string StreamKeyPreferenceKey = "YoutubeConfig.StreamKey";

        public string Load()
            => PlayerPrefsUtil.GetStringValueByKey( StreamKeyPreferenceKey ) ?? string.Empty;

        public void Save( string streamKey )
            => PlayerPrefsUtil.SetStringValueByKey( StreamKeyPreferenceKey, streamKey ?? string.Empty );
    }
}
