using Cysharp.Threading.Tasks;
using StudioRendererSDK.Domain;
using System;
using UniRx;

namespace LiveAppUI.Model
{
    /// <summary>
    /// OBS Agent 설정을 사용할 수 없는 빌드용 Model
    /// </summary>
    /// <remarks>
    /// 별도 OBS Agent 앱을 사용하는 경우, OBS 설정은 Agent 앱의 UI에서 수행.
    /// </remarks>
    public class InvalidObsAgentSettingModel : IObsAgentSettingModel
    {
        private const string NotSupportedMessage = "[Error] OBS 설정은 OBS Agent 앱에서 변경하세요.";

        public bool IsAvailable => false;

        public IObservable<ObsAgentSettingData> OnSettingChanged => Observable.Empty<ObsAgentSettingData>();

        public ObsAgentSettingResult ApplySetting( ObsAgentSettingData data )
            => ObsAgentSettingResult.Fail( NotSupportedMessage );

        public ObsAgentSettingResult RegenerateAgentToken()
            => ObsAgentSettingResult.Fail( NotSupportedMessage );

        public UniTask<ObsAgentSettingResult> LaunchObsProcess()
            => UniTask.FromResult( ObsAgentSettingResult.Fail( NotSupportedMessage ) );
    }
}
