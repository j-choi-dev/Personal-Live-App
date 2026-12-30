#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioSystemSDK.Infrastructure;
using System;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObsAgent
{
    /// <summary>
    /// OBS Agent 단독 앱용 View (UI ↔ ObsAgentHost 연결만 담당)
    /// </summary>
    public sealed class ObsAgentController : MonoBehaviour
    {
        [Header("Required Input Fields")]
        [SerializeField] private TMP_Text _youtubeOAuthClientIdInput;
        [SerializeField] private TMP_Text _endPointOutput;
        [SerializeField] private TMP_InputField _obsExecutablePathInput;
        [SerializeField] private TMP_InputField _obsWebSocketPasswordInput;
        [SerializeField] private TMP_InputField _agentTokenInput;

        [Header("Required Buttons")]
        [SerializeField] private Button _applyAndStartButton;
        [SerializeField] private Button _launchObsButton;
        [SerializeField] private Button _testObsButton;
        [SerializeField] private Button _tokenRegenButton;
        [SerializeField] private Button _copyButtonButton;

        [Header("OBS Setting Input Fields")]
        [SerializeField] private TMP_InputField _obsSceneNameInput;
        [SerializeField] private TMP_InputField _obsSourceNameInput;

        [Header("Required Status")]
        [SerializeField] private TMP_Text _statusText;

        [Header("Crypto")]
        [SerializeField] private CryptoKeySetting _cryptoKeySetting;

        private const float StatusRefreshInterval = 0.5f;

        private ObsAgentHost _host;

        private string _lastMessage = "초기화 중";
        private float _nextStatusRefreshTime;
        private bool _isCommandRunning;

        private void Awake()
        {
            // Agent 단독 앱 전용 설정. (LIVEAPP_STANDALONE 본 앱에서는 이 View를 사용하지 않으므로 영향 없음)
            Application.runInBackground = true;
            Application.targetFrameRate = 60;

            if (ValidateUiReferences() == false)
            {
                enabled = false;
                return;
            }

            _host = new ObsAgentHost(Application.persistentDataPath, _obsSceneNameInput.text, _obsSourceNameInput.text);
            ApplyConfigurationToUi(_host.GetConfigSnapshot());
            RegisterButtonEvents();
        }

        private async void Start()
        {
            string clientId = null;
            if (_cryptoKeySetting == null)
            {
                _host.EnqueueLog("CryptoKeySetting이 Inspector에 연결되지 않았습니다.");
            }
            else
            {
                clientId = await _host.LoadYoutubeAuthAsync(_cryptoKeySetting.CryptoKey);
            }

            // await 중에 파괴되었을 경우
            if (this == null || _host == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(clientId))
            {
                _host.EnqueueLog($"{ObsAgentHost.AuthFileName} 로드에 실패했습니다. YouTube 기능은 사용할 수 없습니다.");
            }
            else if (_youtubeOAuthClientIdInput != null)
            {
                _youtubeOAuthClientIdInput.text = clientId;
            }

            // 실행 직후 Agent 서버를 자동으로 시작한다.
            StartOrRestartAgent();
        }

        private void Update()
        {
            FlushPendingLogs();

            if (Time.unscaledTime >= _nextStatusRefreshTime)
            {
                _nextStatusRefreshTime = Time.unscaledTime + StatusRefreshInterval;
                RefreshStatusText();
            }
        }

        private void RegisterButtonEvents()
        {
            _applyAndStartButton.onClick.AddListener(StartOrRestartAgent);
            _launchObsButton.onClick.AddListener(LaunchObs);
            _testObsButton.onClick.AddListener(TestObsConnection);
            _tokenRegenButton.onClick.AddListener(RegenerateAgentToken);
            _copyButtonButton.onClick.AddListener(CopyConnectionInfo);
        }

        /// <summary>
        /// UI 입력값을 저장하고 Agent HTTP 서버를 재시작한다.
        /// </summary>
        private void StartOrRestartAgent()
        {
            try
            {
                ApplyUiToHost();
                _endPointOutput.text = string.Empty;
                _host.StartOrRestartServer();
            }
            catch (Exception exception)
            {
                _host.EnqueueLog($"Agent 서버 시작 실패: {exception.Message}");
            }
            _endPointOutput.text = _host.IsServerRunning ? ObsAgentHost.GetAgentEndpoint() : string.Empty;
            RefreshStatusText();
        }

        private void LaunchObs()
        {
            RunOperation(token => _host.Operations.LaunchObsAsync(token));
        }

        private void TestObsConnection()
        {
            RunOperation(token => _host.Operations.TestConnectionAsync(token));
        }

        private void RegenerateAgentToken()
        {
            try
            {
                string newToken = _host.RegenerateAgentToken();
                _agentTokenInput.SetTextWithoutNotify(newToken);
                RefreshStatusText();
            }
            catch (Exception exception)
            {
                _host.EnqueueLog($"Agent Token 재생성 실패: {exception.Message}");
            }
        }

        private void CopyConnectionInfo()
        {
            try
            {
                GUIUtility.systemCopyBuffer = _host.CreateConnectionInfoText();
                _host.EnqueueLog("Endpoint와 Agent Token을 클립보드에 복사했습니다.");
            }
            catch (Exception exception)
            {
                _host.EnqueueLog($"연결 정보 복사 실패: {exception.Message}");
            }
        }

        private async void RunOperation(Func<CancellationToken, Task<AgentApiResponse>> operation)
        {
            if (_isCommandRunning)
            {
                _host.EnqueueLog("이전 작업이 아직 실행 중입니다.");
                return;
            }

            _isCommandRunning = true;
            SetButtonsInteractable(false);

            try
            {
                ApplyUiToHost();
                AgentApiResponse response = await operation(_host.LifetimeToken);
                _host.EnqueueLog(response.success ? response.message : $"실패: {response.message}");
            }
            catch (OperationCanceledException)
            {
                _host?.EnqueueLog("작업이 취소되었습니다.");
            }
            catch (Exception exception)
            {
                _host?.EnqueueLog($"작업 중 오류: {exception.Message}");
            }
            finally
            {
                _isCommandRunning = false;
                // await 중에 파괴되었을 경우 UI를 건드리지 않음
                if (this != null)
                {
                    SetButtonsInteractable(true);
                    RefreshStatusText();
                }
            }
        }

        /// <summary>
        /// UI 입력값을 Host에 반영(검증 + 저장)하고, 정규화된 OBS 경로를 UI에 다시 표시한다.
        /// </summary>
        private void ApplyUiToHost()
        {
            var settings = new ObsAgentUserSettings
            {
                obsExecutablePath = _obsExecutablePathInput.text,
                obsWebSocketPassword = _obsWebSocketPasswordInput.text,
                agentToken = _agentTokenInput.text,
                obsSceneName = _obsSceneNameInput.text,
                obsSourceName = _obsSourceNameInput.text
            };

            ObsAgentConfiguration applied = _host.ApplySettings(settings);
            _obsExecutablePathInput.SetTextWithoutNotify(applied.obsExecutablePath);
        }

        private void ApplyConfigurationToUi(ObsAgentConfiguration config)
        {
            _obsExecutablePathInput.SetTextWithoutNotify(config.obsExecutablePath);
            _obsWebSocketPasswordInput.SetTextWithoutNotify(config.obsWebSocketPassword);
            _agentTokenInput.SetTextWithoutNotify(config.agentToken);
            _obsSceneNameInput.SetTextWithoutNotify(config.youtubeObsSceneName);
            _obsSourceNameInput.SetTextWithoutNotify(config.youtubeObsSourceName);
        }

        private void RefreshStatusText()
        {
            if (_statusText == null || _host == null)
            {
                return;
            }

            bool serverRunning = _host.IsServerRunning;
            bool obsRunning = _host.Operations.IsObsRunning();
            string endpoint = ObsAgentHost.GetAgentEndpoint();

            _statusText.text = $"Agent: {(serverRunning ? "RUNNING" : "STOPPED")}\nOBS: {(obsRunning ? "RUNNING" : "STOPPED")}\nEndpoint: {endpoint}\nOBS WebSocket: 127.0.0.1:{ObsAgentHost.ObsWebSocketPort}\nStatus: {_lastMessage}";
        }

        private void FlushPendingLogs()
        {
            if (_host == null)
            {
                return;
            }

            while (_host.TryDequeueLog(out string message))
            {
                _lastMessage = message;
                Debug.Log(message);
            }
        }

        private void SetButtonsInteractable(bool interactable)
        {
            _applyAndStartButton.interactable = interactable;
            _launchObsButton.interactable = interactable;
            _testObsButton.interactable = interactable;
            _tokenRegenButton.interactable = interactable;
            _copyButtonButton.interactable = true;
        }

        private bool ValidateUiReferences()
        {
            bool valid = _endPointOutput != null &&
                _obsExecutablePathInput != null &&
                _obsWebSocketPasswordInput != null &&
                _agentTokenInput != null &&
                _obsSceneNameInput != null &&
                _obsSourceNameInput != null &&
                _applyAndStartButton != null &&
                _launchObsButton != null &&
                _testObsButton != null &&
                _tokenRegenButton != null &&
                _copyButtonButton != null &&
                _statusText != null;

            if (!valid)
            {
                Debug.LogError("ObsAgentController의 필수 UI 참조가 Inspector에 연결되지 않았습니다.");
            }

            return valid;
        }

        private void Shutdown()
        {
            if (_host == null)
            {
                return;
            }

            // 종료 직전 로그도 Console에 남긴다
            FlushPendingLogs();
            _host.Dispose();
            _host = null;
        }

        private void OnApplicationQuit()
        {
            Shutdown();
        }

        private void OnDestroy()
        {
            Shutdown();
        }
    }
}
#endif
