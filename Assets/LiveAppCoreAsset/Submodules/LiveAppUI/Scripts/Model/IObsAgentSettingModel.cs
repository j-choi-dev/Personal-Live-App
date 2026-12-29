using Cysharp.Threading.Tasks;
using StudioRendererSDK.Domain;
using System;

namespace LiveAppUI.Model
{
    public interface IObsAgentSettingModel
    {
        bool IsAvailable { get; }
        IObservable<ObsAgentSettingData> OnSettingChanged { get; }

        ObsAgentSettingResult ApplySetting(ObsAgentSettingData data);
        ObsAgentSettingResult RegenerateAgentToken();
        UniTask<ObsAgentSettingResult> LaunchObsProcess();
    }
}
