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
        [SerializeField] private TMP_Text _agentTokenText = null;
        [SerializeField] private TMP_Text _runningStateText = null;
        [SerializeField] private TMP_Text _messageLogText = null;

        // 메시지 로그에 남길 최대 줄 수
        [SerializeField] private int _maxMessageLines = 50;

        private readonly Queue<string> _messageLines = new Queue<string>();

        public IObservable<Unit> OnClickRestartServer => _restartServerButton.OnClick;
        public IObservable<Unit> OnClickTestObs => _testObsButton.OnClick;
        public IObservable<Unit> OnClickCopyConnectionInfo => _copyConnectionInfoButton.OnClick;

        public IObservable<Unit> OnClickClose => Observable.Empty<Unit>();
        public IObservable<Unit> OnClickCancle => Observable.Empty<Unit>();
        public bool IsActive => gameObject.activeSelf;

        public void SetEndpoint( string endpoint )
            => _endpointText.text = string.IsNullOrEmpty( endpoint ) ? "-" : endpoint;

        public void SetAgentToken( string agentToken )
            => _agentTokenText.text = string.IsNullOrEmpty( agentToken ) ? "-" : agentToken;

        public void SetRunningState( bool isServerRunning, bool isObsRunning )
        {
            _runningStateText.text = $"Agent: {( isServerRunning ? "RUNNING" : "STOPPED" )}\n" +
                $"OBS: {( isObsRunning ? "RUNNING" : "STOPPED" )}";
        }

        public void AppendMessage( string message )
        {
            if( string.IsNullOrEmpty( message ) )
            {
                return;
            }

            _messageLines.Enqueue( $"[{DateTime.Now:HH:mm:ss}] {message}" );
            while( _messageLines.Count > Mathf.Max( 1, _maxMessageLines ) )
            {
                _messageLines.Dequeue();
            }

            if( _messageLogText != null )
            {
                _messageLogText.text = string.Join( "\n", _messageLines );
            }
        }

        public void CopyToClipboard( string text )
            => GUIUtility.systemCopyBuffer = text ?? string.Empty;

        public void SetInteractable( bool isInteractable )
        {
            _restartServerButton.Interactable = isInteractable;
            _testObsButton.Interactable = isInteractable;
            // 연결 정보 복사는 처리 중에도 가능
            _copyConnectionInfoButton.Interactable = true;
        }

        public void SetActive( bool isActive )
            => gameObject.SetActive( isActive );
    }
}
