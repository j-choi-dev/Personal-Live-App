using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using TMPro;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    /// <summary>
    /// OBS Agent exe 의 서버 / 연결 정보 / 메시지 화면
    /// </summary>
    public class ObsAgentServerView : MonoBehaviour, IObsAgentServerView
    {
        [SerializeField] private ObservableButton _restartServerButton = null;
        [SerializeField] private ObservableButton _testObsButton = null;
        [SerializeField] private ObservableButton _copyConnectionInfoButton = null;

        [SerializeField] private TMP_Text _endpointText = null;
        // 선택 · 복사할 수 있도록 InputField 를 읽기 전용으로 사용
        [SerializeField] private TMP_InputField _agentTokenInput = null;
        [SerializeField] private TMP_Text _youtubeOAuthText = null;
        // 선택 항목 (미연결 시 표시하지 않음)
        [SerializeField] private TMP_Text _runningStateText = null;
        [SerializeField] private TMP_Text _messageLogText = null;

        // 메시지 로그에 남길 최대 줄 수
        [SerializeField] private int _maxMessageLines = 50;

        private readonly Queue<string> _messageLines = new Queue<string>();

        private void Awake()
        {
            if (_agentTokenInput != null)
            {
                _agentTokenInput.readOnly = true;
            }
        }

        public IObservable<Unit> OnClickRestartServer => _restartServerButton.OnClick;
        public IObservable<Unit> OnClickTestObs => _testObsButton.OnClick;
        public IObservable<Unit> OnClickCopyConnectionInfo => _copyConnectionInfoButton.OnClick;

        public IObservable<Unit> OnClickClose => Observable.Empty<Unit>();
        public IObservable<Unit> OnClickCancle => Observable.Empty<Unit>();
        public bool IsActive => gameObject.activeSelf;

        public void SetEndpoint(string endpoint)
            => _endpointText.text = string.IsNullOrEmpty(endpoint) ? "-" : endpoint;

        public void SetAgentToken(string agentToken)
        {
            if (_agentTokenInput != null)
            {
                _agentTokenInput.SetTextWithoutNotify(agentToken ?? string.Empty);
            }
        }

        public void SetYoutubeOAuthState(string stateText)
        {
            if (_youtubeOAuthText != null)
            {
                _youtubeOAuthText.text = stateText ?? string.Empty;
            }
        }

        public void SetRunningState(bool isServerRunning, bool isObsRunning)
        {
            if (_runningStateText == null)
            {
                return;
            }
            _runningStateText.text = $"Agent: {(isServerRunning ? "RUNNING" : "STOPPED")} / " +
                $"OBS: {(isObsRunning ? "RUNNING" : "STOPPED")}";
        }

        public void AppendMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            _messageLines.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
            while (_messageLines.Count > Mathf.Max(1, _maxMessageLines))
            {
                _messageLines.Dequeue();
            }

            if (_messageLogText != null)
            {
                _messageLogText.text = string.Join("\n", _messageLines);
            }
        }

        public void CopyToClipboard(string text)
            => GUIUtility.systemCopyBuffer = text ?? string.Empty;

        public void SetInteractable(bool isInteractable)
        {
            _restartServerButton.Interactable = isInteractable;
            _testObsButton.Interactable = isInteractable;
            // 연결 정보 복사는 처리 중에도 가능
            _copyConnectionInfoButton.Interactable = true;
        }

        public void SetActive(bool isActive)
            => gameObject.SetActive(isActive);
    }
}
