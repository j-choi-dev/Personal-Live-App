using LiveApp.Util;
using StudioRendererSDK.Domain;

namespace StudioRendererSDK.Infrastructure
{
    /// <summary>
    /// PlayerPrefs 를 사용한 IYoutubeStreamKeyDomain 구현
    /// </summary>
    public sealed class YoutubeStreamKeyInfrastructure : IYoutubeStreamKeyDomain
    {
        private const string StreamKeyPreferenceKey = "YoutubeConfig.StreamKey";
        // 이전 버전에서 사용하던 키 (오타). 새 키에 값이 없을 때 한 번만 읽어서 옮긴다
        private const string LegacyStreamKeyPreferenceKey = "YoutubeCOnfig.StreamKey";

        public string Load()
        {
            string streamKey = PlayerPrefsUtil.GetStringValueByKey(StreamKeyPreferenceKey);
            if (string.IsNullOrEmpty(streamKey) == false)
            {
                return streamKey;
            }

            string legacyStreamKey = PlayerPrefsUtil.GetStringValueByKey(LegacyStreamKeyPreferenceKey);
            if (string.IsNullOrEmpty(legacyStreamKey))
            {
                return string.Empty;
            }
            Save(legacyStreamKey);
            return legacyStreamKey;
        }

        public void Save(string streamKey)
            => PlayerPrefsUtil.SetStringValueByKey(StreamKeyPreferenceKey, streamKey ?? string.Empty);
    }
}
