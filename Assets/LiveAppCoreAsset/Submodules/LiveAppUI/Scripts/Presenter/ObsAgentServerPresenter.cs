using Cysharp.Threading.Tasks;
using LiveAppUI.Model;
using System;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    /// <summary>
    /// OBS Agent exe 의 서버 화면 Presenter
    /// </summary>
    public class ObsAgentServerPresenter : MonoBehaviour
    {
        // 프로세스 조회가 들어가므로 너무 짧게 하지 않음
        private const float StateRefreshIntervalSeconds = 0.5f;

        // Client ID 표시 시 남길 끝부분 글자 수 (".apps.googleusercontent.com" 앞부분)
        private const int VisibleClientIdLength = 8;
        private const string GoogleClientIdSuffix = ".apps.googleusercontent.com";

        private IObsAgentServerView _serverView;
        private IObsAgentServerModel _serverModel;

        private bool _isProcessing;

        [Inject]
        public void Initialize(IObsAgentServerView serverView,
            IObsAgentServerModel serverModel)
        {
            _serverView = serverView;
            _serverModel = serverModel;
        }

        private void Awake()
        {
            SubscribeView();
            SubscribeModel();
        }

        private void Start()
        {
            InitializeAsync().Forget();
        }

        private void SubscribeView()
        {
            _serverView.OnClickRestartServer
                .Subscribe(_ => RestartServer())
                .AddTo(this);
            _serverView.OnClickTestObs
                .Subscribe(_ => TestObsConnectionAsync().Forget())
                .AddTo(this);
            _serverView.OnClickCopyConnectionInfo
                .Subscribe(_ => CopyConnectionInfo())
                .AddTo(this);
        }

        private void SubscribeModel()
        {
            _serverModel.OnSystemMessageChanged
                .Subscribe(message =>
                {
                    _serverView.AppendMessage(message);
                    Debug.Log($"[OBS Agent] {message}");
                })
                .AddTo(this);
            _serverModel.OnServerRunningChanged
                .Subscribe(_ => RefreshState())
                .AddTo(this);
            _serverModel.OnAgentTokenChanged
                .Subscribe(token => _serverView.SetAgentToken(token))
                .AddTo(this);

            // OBS 실행 여부는 통지가 없으므로 주기적으로 확인
            Observable.Interval(TimeSpan.FromSeconds(StateRefreshIntervalSeconds))
                .Subscribe(_ => RefreshState())
                .AddTo(this);
        }

        private async UniTaskVoid InitializeAsync()
        {
            _isProcessing = true;
            _serverView.SetInteractable(false);
            try
            {
                await _serverModel.InitializeAsync();
            }
            finally
            {
                _isProcessing = false;
                // 초기화 중에 Scene 이 종료된 경우 대비
                if (this != null)
                {
                    _serverView.SetInteractable(true);
                    _serverView.SetAgentToken(_serverModel.AgentToken);
                    _serverView.SetYoutubeOAuthState(CreateYoutubeOAuthStateText(_serverModel.YoutubeOAuthClientId));
                    RefreshState();
                }
            }
        }

        private void RestartServer()
        {
            if (_isProcessing)
            {
                return;
            }
            _serverModel.RestartServer();
            RefreshState();
        }

        private async UniTaskVoid TestObsConnectionAsync()
        {
            if (_isProcessing)
            {
                return;
            }
            _isProcessing = true;
            _serverView.SetInteractable(false);
            try
            {
                await _serverModel.TestObsConnectionAsync();
            }
            finally
            {
                _isProcessing = false;
                if (this != null)
                {
                    _serverView.SetInteractable(true);
                }
            }
        }

        private void CopyConnectionInfo()
        {
            string text = _serverModel.CreateConnectionInfoText();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            _serverView.CopyToClipboard(text);
            _serverView.AppendMessage("Endpoint와 Agent Token을 클립보드에 복사했습니다.");
        }

        /// <summary>
        /// Client ID 는 끝부분만 남기고 가려서 표시
        /// </summary>
        private static string CreateYoutubeOAuthStateText(string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return "사용 불가 (youtubeAuth.bin 없음)";
            }

            string id = clientId.Trim();
            string suffix = string.Empty;
            if (id.EndsWith(GoogleClientIdSuffix, StringComparison.OrdinalIgnoreCase))
            {
                suffix = GoogleClientIdSuffix;
                id = id.Substring(0, id.Length - GoogleClientIdSuffix.Length);
            }

            string visible = id.Length > VisibleClientIdLength
                ? id.Substring(id.Length - VisibleClientIdLength)
                : id;
            return $"사용 가능 (…{visible}{suffix})";
        }

        private void RefreshState()
        {
            bool isServerRunning = _serverModel.IsServerRunning;
            _serverView.SetRunningState(isServerRunning, _serverModel.IsObsRunning);
            _serverView.SetEndpoint(isServerRunning ? _serverModel.Endpoint : string.Empty);
        }
    }
}
