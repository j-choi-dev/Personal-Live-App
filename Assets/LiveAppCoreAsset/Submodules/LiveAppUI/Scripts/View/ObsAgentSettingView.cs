using LiveAppUI.Presenter;
using System;
using TMPro;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    public class ObsAgentSettingView : MonoBehaviour, IObsAgentSettingView
    {
        [SerializeField] private ObservableInput _obsExecutablePathInput = null;
        [SerializeField] private ObservableInput _obsWebSocketPasswordInput = null;
        [SerializeField] private ObservableInput _obsSceneNameInput = null;
        [SerializeField] private ObservableInput _obsSourceNameInput = null;

        [SerializeField] private ObservableButton _applyButton = null;
        [SerializeField] private ObservableButton _launchObsButton = null;
        [SerializeField] private ObservableButton _tokenRegenButton = null;

        [SerializeField] private TMP_Text _statusText = null;

        // ConfigMenuView 의 Agent 탭 버튼 (기능을 사용할 수 없을 때 숨김)
        [SerializeField] private GameObject _tabButton = null;

        public IObservable<Unit> OnClickApply => _applyButton.OnClick;
        public IObservable<Unit> OnClickLaunchObs => _launchObsButton.OnClick;
        public IObservable<Unit> OnClickRegenerateToken => _tokenRegenButton.OnClick;

        public IObservable<Unit> OnClickClose => Observable.Empty<Unit>();
        public IObservable<Unit> OnClickCancle => Observable.Empty<Unit>();

        public bool IsActive => gameObject.activeSelf;

        public string ObsExecutablePath => _obsExecutablePathInput.Text.Trim();
        
        public string ObsWebSocketPassword => _obsWebSocketPasswordInput.Text;
        public string ObsSceneName => _obsSceneNameInput.Text.Trim();
        public string ObsSourceName => _obsSourceNameInput.Text.Trim();

        public void SetSettingWithoutNotify(string obsExecutablePath, string obsWebSocketPassword, string obsSceneName, string obsSourceName)
        {
            _obsExecutablePathInput.SetTextWithoutNotify(obsExecutablePath ?? string.Empty);
            _obsWebSocketPasswordInput.SetTextWithoutNotify(obsWebSocketPassword ?? string.Empty);
            _obsSceneNameInput.SetTextWithoutNotify(obsSceneName ?? string.Empty);
            _obsSourceNameInput.SetTextWithoutNotify(obsSourceName ?? string.Empty);
        }

        public void SetStatusText(string text)
            => _statusText.text = text ?? string.Empty;

        public void SetInteractable(bool isInteractable)
        {
            _obsExecutablePathInput.Interactable = isInteractable;
            _obsWebSocketPasswordInput.Interactable = isInteractable;
            _obsSceneNameInput.Interactable = isInteractable;
            _obsSourceNameInput.Interactable = isInteractable;
            _applyButton.Interactable = isInteractable;
            _launchObsButton.Interactable = isInteractable;
            _tokenRegenButton.Interactable = isInteractable;
        }

        public void SetAvailable(bool isAvailable)
        {
            if (_tabButton != null)
            {
                _tabButton.SetActive(isAvailable);
            }
            if (isAvailable == false)
            {
                gameObject.SetActive(false);
            }
        }

        public void SetActive(bool isActive)
            => gameObject.SetActive(isActive);
    }
}
