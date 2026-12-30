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
    /// <remarks>
    /// 처리 결과 메시지는 각 Context 가 OnSystemMessageChanged 로 통지하므로 여기서 따로 표시하지 않는다.
    /// </remarks>
    public class ObsAgentServerPresenter : MonoBehaviour
    {
        // 프로세스 조회가 들어가므로 너무 짧게 하지 않음
        private const float StateRefreshIntervalSeconds = 0.5f;

        private IObsAgentServerView _serverView;
        private IObsAgentServerModel _serverModel;

        private bool _isProcessing;

        [Inject]
        public void Initialize( IObsAgentServerView serverView,
            IObsAgentServerModel serverModel )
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
                .Subscribe( _ => RestartServer() )
                .AddTo( this );
            _serverView.OnClickTestObs
                .Subscribe( _ => TestObsConnectionAsync().Forget() )
                .AddTo( this );
            _serverView.OnClickCopyConnectionInfo
                .Subscribe( _ => CopyConnectionInfo() )
                .AddTo( this );
        }

        private void SubscribeModel()
        {
            _serverModel.OnSystemMessageChanged
                .Subscribe( message =>
                {
                    _serverView.AppendMessage( message );
                    Debug.Log( $"[OBS Agent] {message}" );
                } )
                .AddTo( this );
            _serverModel.OnServerRunningChanged
                .Subscribe( _ => RefreshState() )
                .AddTo( this );
            _serverModel.OnAgentTokenChanged
                .Subscribe( token => _serverView.SetAgentToken( token ) )
                .AddTo( this );

            // OBS 실행 여부는 통지가 없으므로 주기적으로 확인
            Observable.Interval( TimeSpan.FromSeconds( StateRefreshIntervalSeconds ) )
                .Subscribe( _ => RefreshState() )
                .AddTo( this );
        }

        private async UniTaskVoid InitializeAsync()
        {
            _isProcessing = true;
            _serverView.SetInteractable( false );
            try
            {
                await _serverModel.InitializeAsync();
            }
            finally
            {
                _isProcessing = false;
                // 초기화 중에 Scene 이 종료된 경우 대비
                if( this != null )
                {
                    _serverView.SetInteractable( true );
                    _serverView.SetAgentToken( _serverModel.AgentToken );
                    RefreshState();
                }
            }
        }

        private void RestartServer()
        {
            if( _isProcessing )
            {
                return;
            }
            _serverModel.RestartServer();
            RefreshState();
        }

        private async UniTaskVoid TestObsConnectionAsync()
        {
            if( _isProcessing )
            {
                return;
            }
            _isProcessing = true;
            _serverView.SetInteractable( false );
            try
            {
                await _serverModel.TestObsConnectionAsync();
            }
            finally
            {
                _isProcessing = false;
                if( this != null )
                {
                    _serverView.SetInteractable( true );
                }
            }
        }

        private void CopyConnectionInfo()
        {
            string text = _serverModel.CreateConnectionInfoText();
            if( string.IsNullOrEmpty( text ) )
            {
                return;
            }
            _serverView.CopyToClipboard( text );
            _serverView.AppendMessage( "Endpoint와 Agent Token을 클립보드에 복사했습니다." );
        }

        private void RefreshState()
        {
            bool isServerRunning = _serverModel.IsServerRunning;
            _serverView.SetRunningState( isServerRunning, _serverModel.IsObsRunning );
            _serverView.SetEndpoint( isServerRunning ? _serverModel.Endpoint : string.Empty );
        }
    }
}
