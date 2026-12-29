using Cysharp.Threading.Tasks;
using StudioRendererSDK.Application;
using StudioRendererSDK.Domain;
using System;

namespace LiveAppUI.Model
{
    public class ObsAgentSettingModel : IObsAgentSettingModel
    {
        private IObsAgentSettingContext _obsAgentSettingContext;

        public bool IsAvailable => _obsAgentSettingContext.IsAvailable;
        public IObservable<ObsAgentSettingData> OnSettingChanged => _obsAgentSettingContext.OnSettingChanged;

        public ObsAgentSettingModel(IObsAgentSettingContext obsAgentSettingContext)
        {
            _obsAgentSettingContext = obsAgentSettingContext;
        }

        public ObsAgentSettingResult ApplySetting(ObsAgentSettingData data)
            => _obsAgentSettingContext.ApplySetting(data);

        public ObsAgentSettingResult RegenerateAgentToken()
            => _obsAgentSettingContext.RegenerateAgentToken();

        public async UniTask<ObsAgentSettingResult> LaunchObsProcess()
            => await _obsAgentSettingContext.LaunchObsProcess();
    }
}
