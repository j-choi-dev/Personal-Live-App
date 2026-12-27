using Cysharp.Threading.Tasks;
using StudioRendererSDK.Domain;
using System;

namespace StudioRendererSDK.Application
{
    public interface IObsAgentSettingContext
    {
        bool IsAvailable { get; }
        IObservable<ObsAgentSettingData> OnSettingChanged { get; }

        ObsAgentSettingResult ApplySetting(ObsAgentSettingData data);
        ObsAgentSettingResult RegenerateAgentToken();
        UniTask<ObsAgentSettingResult> LaunchObsProcess();
    }
}
