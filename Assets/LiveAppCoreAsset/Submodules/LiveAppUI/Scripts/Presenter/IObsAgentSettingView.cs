using System;
using UniRx;

namespace LiveAppUI.Presenter
{
    /// <summary>
    /// 내장 OBS Agent 설정 View Interface (ConfigMenuView_PC 의 Agent 탭)
    /// </summary>
    public interface IObsAgentSettingView : IViewBase
    {
        IObservable<Unit> OnClickApply { get; }
        IObservable<Unit> OnClickLaunchObs { get; }
        IObservable<Unit> OnClickRegenerateToken { get; }

        string ObsExecutablePath { get; }
        string ObsWebSocketPassword { get; }
        string ObsSceneName { get; }
        string ObsSourceName { get; }

        void SetSettingWithoutNotify(string obsExecutablePath, string obsWebSocketPassword, string obsSceneName, string obsSourceName);
        void SetStatusText(string text);
        void SetInteractable(bool isInteractable);

        /// <summary>
        /// 기능 사용 가능 여부. false면 탭 버튼과 View를 숨긴다.
        /// </summary>
        void SetAvailable(bool isAvailable);
    }
}
