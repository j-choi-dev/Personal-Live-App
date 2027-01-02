#if LIVEAPP_STANDALONE && (UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX)
using Cysharp.Threading.Tasks;
using StudioObsAgentSDK.Application;
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Application;
using StudioRendererSDK.Domain;
using System;
using System.Threading;
using System.Threading.Tasks;
using UniRx;

namespace LiveAppUI.Model
{
    /// <summary>
    /// LIVEAPP_STANDALONE 용 IObsAgentModel (같은 프로세스 안의 OBS Agent 사용)
    /// </summary>
    /// <remarks>
    /// HTTP 대신 Agent SDK 의 Context 에 직접 분배.
    /// => 시작 시 IAgentConfigContext 초기화 → (성공 시) IAgentServerContext 시작 순서로 분배.
    /// Agent 서버는 WebRTC 송신 (VideoSignaling) 을 위해 계속 실행.(메인 스레드 (Zenject 생성 시점) 에서 생성되어야 함.)
    /// </remarks>
    public sealed class LocalObsAgentModel : IObsAgentModel, IDisposable
    {
        // OBS · 렌더러 모두 같은 PC 에 있으므로 외부 접속을 받지 않음 (Windows 방화벽 확인 창도 뜨지 않음)
        private const AgentServerScope ServerScope = AgentServerScope.LocalOnly;

        private readonly IAgentConfigContext _agentConfigContext;
        private readonly IAgentServerContext _agentServerContext;
        private readonly IObsControlContext _obsControlContext;
        private readonly IYoutubeLiveContext _youtubeLiveContext;
        private readonly IVideoSignalingContext _videoSignalingContext;
        private readonly IRenderSendContext _renderSendContext;
        private readonly IYoutubeStreamKeyContext _youtubeStreamKeyContext;

        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        private readonly Subject<string> _onModelMessageChanged = new Subject<string>();
        private readonly ReplaySubject<string> _onEndPointChanged = new ReplaySubject<string>( 1 );
        private readonly ReplaySubject<string> _onAgentTokenChanged = new ReplaySubject<string>( 1 );
        private readonly Subject<bool> _onAgentConnectionChanged = new Subject<bool>();

        private readonly Task<bool> _initializeTask;

        public IObservable<string> OnSystemMessageChanged => Observable
            .Merge(
                _onModelMessageChanged,
                _agentConfigContext.OnSystemMessageChanged,
                _agentServerContext.OnSystemMessageChanged,
                _obsControlContext.OnSystemMessageChanged,
                _youtubeLiveContext.OnSystemMessageChanged,
                _videoSignalingContext.OnSystemMessageChanged,
                _renderSendContext.OnMessageChanged )
            .ObserveOnMainThread();

        public IObservable<string> OnEndPointChanged => _onEndPointChanged.ObserveOnMainThread();
        public IObservable<string> OnAgentTokenChanged => _onAgentTokenChanged.ObserveOnMainThread();
        public IObservable<string> OnStreamKeyChanged => _youtubeStreamKeyContext.OnStreamKeyChanged;
        public IObservable<bool> OnAgentConnectionChanged => _onAgentConnectionChanged.ObserveOnMainThread();
        public IObservable<bool> OnRendererConnectionChanged => _renderSendContext.OnRendererConnectionChanged;

        // 기존 내장 Agent 와 동일하게 통지하지 않음 (OBS 상태 조회 API 가 없으므로)
        public IObservable<bool> OnStreamingChanged => Observable.Never<bool>();
        public IObservable<bool> OnRecordingChanged => Observable.Never<bool>();

        public LocalObsAgentModel( IAgentConfigContext agentConfigContext,
            IAgentServerContext agentServerContext,
            IObsControlContext obsControlContext,
            IYoutubeLiveContext youtubeLiveContext,
            IVideoSignalingContext videoSignalingContext,
            IRenderSendContext renderSendContext,
            IYoutubeStreamKeyContext youtubeStreamKeyContext )
        {
            _agentConfigContext = agentConfigContext;
            _agentServerContext = agentServerContext;
            _obsControlContext = obsControlContext;
            _youtubeLiveContext = youtubeLiveContext;
            _videoSignalingContext = videoSignalingContext;
            _renderSendContext = renderSendContext;
            _youtubeStreamKeyContext = youtubeStreamKeyContext;

            // OBS 창으로 포커스가 이동해도 렌더링 / WebRTC 송신이 멈추지 않도록 함
            UnityEngine.Application.runInBackground = true;

            // Token 재생성 · 설정 적용 시 화면의 Token 도 갱신
            _agentConfigContext.OnConfigChanged
                .Select( config => config.agentToken )
                .Where( token => string.IsNullOrEmpty( token ) == false )
                .DistinctUntilChanged()
                .Subscribe( token => _onAgentTokenChanged.OnNext( token ) )
                .AddTo( _disposables );

            _initializeTask = InitializeAsync();
        }

        #region IObsAgentModel

        public async UniTask<bool> AgentConnectProcess( string endPoint, string token )
        {
            // 같은 프로세스 안의 Agent 를 사용하므로 화면의 Endpoint / Token 은 사용하지 않음
            if( await EnsureServerRunningAsync() == false )
            {
                return false;
            }

            PublishMessage( "[SYSTEM] 내장 Agent :: OBS WebSocket 연결 확인 중..." );
            ObsCommandResult result = await _obsControlContext.RequestAsync( ObsRequestType.GetVersion, CancellationToken.None );
            if( result.IsSuccess == false )
            {
                return false;
            }

            _onAgentConnectionChanged.OnNext( true );
            PublishMessage( $"[SYSTEM] 내장 OBS Agent 연결 성공\nEndpoint: {_agentConfigContext.GetLocalEndpoint()}" );
            return true;
        }

        public async UniTask<bool> StreamingProcess( bool isStart )
            => await RequestObsAsync( isStart ? ObsRequestType.StartStream : ObsRequestType.StopStream );

        public async UniTask<bool> RecordingProcess( bool isStart )
            => await RequestObsAsync( isStart ? ObsRequestType.StartRecord : ObsRequestType.StopRecord );

        public async UniTask<bool> StartVideoLinkAsync( string endPoint, string token )
        {
            // 같은 프로세스 안의 Agent 에 Loopback 으로 접속 (화면의 값은 사용하지 않음)
            if( await EnsureServerRunningAsync() == false )
            {
                return false;
            }
            return await _renderSendContext.StartVideoLinkAsync(
                _agentConfigContext.GetLocalEndpoint(),
                _agentConfigContext.Current.agentToken );
        }

        public void StopVideoLink()
            => _renderSendContext.StopVideoLink();

        public UniTask<bool> PrepareYoutubeLiveProcess( YoutubeLivePrepareRequest request )
        {
            if( request == null )
            {
                PublishMessage( "[Error] YouTube 방송 준비 요청이 비어 있습니다." );
                return UniTask.FromResult( false );
            }

            _youtubeStreamKeyContext.Save( request.streamKey );
            return UniTask.FromResult( RunYoutubeCommand( () => _youtubeLiveContext.BeginPrepare( request ) ) );
        }

        public UniTask<bool> StartYoutubeLiveProcess()
            => UniTask.FromResult( RunYoutubeCommand( () => _youtubeLiveContext.BeginStart() ) );

        public UniTask<bool> StopYoutubeLiveProcess()
            => UniTask.FromResult( RunYoutubeCommand( () => _youtubeLiveContext.BeginStop() ) );

        public UniTask<YoutubeLiveStatusResponse> GetYoutubeLiveStatusProcess()
            => UniTask.FromResult( _youtubeLiveContext.GetStatus() );

        #endregion

        /// <summary>
        /// 설정 초기화 → Agent 서버 시작
        /// </summary>
        private async Task<bool> InitializeAsync()
        {
            try
            {
                // 설정 초기화 (youtubeAuth.bin 포함, 메인 스레드에서 호출)
                ObsCommandResult initializeResult = await _agentConfigContext.InitializeAsync();
                if( initializeResult.IsSuccess == false )
                {
                    return false;
                }
                _onAgentTokenChanged.OnNext( _agentConfigContext.Current.agentToken );

                // 초기화된 설정으로 서버 시작 (같은 PC 에서 Agent exe 가 실행 중이면 포트 충돌로 실패)
                ObsCommandResult startResult = _agentServerContext.StartOrRestart( ServerScope );
                if( startResult.IsSuccess == false )
                {
                    return false;
                }

                _onEndPointChanged.OnNext( _agentConfigContext.GetLocalEndpoint() );
                PublishMessage( "[SYSTEM] 내장 OBS Agent 준비 완료. Connect로 OBS WebSocket 연결을 확인하세요." );
                return true;
            }
            catch( Exception exception )
            {
                PublishMessage( $"[Error] 내장 OBS Agent 초기화 실패 :: {exception.Message}" );
                return false;
            }
        }

        /// <summary>
        /// 초기화 완료를 기다린 뒤 서버 실행 상태 확인 (정지 상태면 다시 시작)
        /// </summary>
        private async UniTask<bool> EnsureServerRunningAsync()
        {
            await _initializeTask;

            // 초기화 시 실패 (포트 충돌 등) 했어도 원인을 해결했을 수 있으므로 한 번 더 시도
            if( _agentServerContext.IsRunning == false
                && _agentServerContext.StartOrRestart( ServerScope ).IsSuccess == false )
            {
                return false;
            }

            _onEndPointChanged.OnNext( _agentConfigContext.GetLocalEndpoint() );
            return true;
        }

        private async UniTask<bool> RequestObsAsync( ObsRequestType requestType )
        {
            ObsCommandResult result = await _obsControlContext.RequestAsync( requestType, CancellationToken.None );
            return result.IsSuccess;
        }

        private bool RunYoutubeCommand( Func<YoutubeLiveStatusResponse> command )
        {
            try
            {
                YoutubeLiveStatusResponse status = command();
                if( status != null && status.success == false )
                {
                    PublishMessage( $"[Error] YouTube :: {status.message}" );
                }
                return status != null && status.success;
            }
            catch( Exception exception )
            {
                PublishMessage( $"[Error] YouTube :: {exception.Message}" );
                return false;
            }
        }

        private void PublishMessage( string message )
            => _onModelMessageChanged.OnNext( message );

        public void Dispose()
        {
            _disposables.Dispose();
            _onModelMessageChanged.OnCompleted();
            _onModelMessageChanged.Dispose();
            _onEndPointChanged.OnCompleted();
            _onEndPointChanged.Dispose();
            _onAgentTokenChanged.OnCompleted();
            _onAgentTokenChanged.Dispose();
            _onAgentConnectionChanged.OnCompleted();
            _onAgentConnectionChanged.Dispose();
        }
    }
}
#endif
