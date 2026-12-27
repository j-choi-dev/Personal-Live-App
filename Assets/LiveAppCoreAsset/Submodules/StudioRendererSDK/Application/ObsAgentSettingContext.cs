using Cysharp.Threading.Tasks;
using StudioRendererSDK.Domain;
using System;

namespace StudioRendererSDK.Application
{
    public class ObsAgentSettingContext : IObsAgentSettingContext
    {
        private IObsAgentSettingDomain _obsAgentSettingDomain;

        public bool IsAvailable => _obsAgentSettingDomain.IsAvailable;
        public IObservable<ObsAgentSettingData> OnSettingChanged => _obsAgentSettingDomain.OnSettingChanged;

        public ObsAgentSettingContext(IObsAgentSettingDomain obsAgentSettingDomain)
        {
            _obsAgentSettingDomain = obsAgentSettingDomain;
        }

        public ObsAgentSettingResult ApplySetting(ObsAgentSettingData data)
            => _obsAgentSettingDomain.ApplySetting(data);

        public ObsAgentSettingResult RegenerateAgentToken()
            => _obsAgentSettingDomain.RegenerateAgentToken();

        public async UniTask<ObsAgentSettingResult> LaunchObsProcess()
            => await _obsAgentSettingDomain.LaunchObsProcess();
    }
}
