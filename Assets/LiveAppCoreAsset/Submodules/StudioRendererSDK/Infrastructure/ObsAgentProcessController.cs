#if LIVEAPP_STANDALONE
using Cysharp.Threading.Tasks;
using LiveApp.Util;
using StudioRendererSDK.Domain;
using StudioSystemSDK.Domain;
using System;
using System.Threading;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;
// TODO ObsAgent 모듈과 StudioRendererSDK.Domain에 같은 이름의 타입이 있으므로(CS0104 방지) 별칭으로만 참조 @Choi
using AgentHost = global::ObsAgent.ObsAgentHost;
using AgentResponse = global::ObsAgent.AgentApiResponse;
using AgentYoutubePrepareRequest = global::ObsAgent.YoutubeLivePrepareRequest;
using AgentYoutubeStatus = global::ObsAgent.YoutubeLiveStatusResponse;
using AgentConfiguration = global::ObsAgent.ObsAgentConfiguration;
using AgentUserSettings = global::ObsAgent.ObsAgentUserSettings;

namespace StudioRendererSDK.Infrastructure
{
    /// <summary>
    /// LIVEAPP_STANDALONE 전용 IObsAgentControlDomain / IObsAgentSettingDomain 구현
    /// </summary>
    public sealed class ObsAgentProcessController : IObsAgentControlDomain, IObsAgentSettingDomain, IDisposable
    {
        // 기존 HTTP 클라이언트(ObsAgentController)와 같은 키를 사용하여 입력값을 이어서 사용
        private const string StreamKeyPreferenceKey = "YoutubeCOnfig.StreamKey";

        // 저장된 설정이 없을 때의 OBS 씬/소스 이름 (ObsAgentConfiguration 기본값과 동일)
        private const string DefaultObsSceneName = "YouTubeLive";
        private const string DefaultObsSourceName = "OBS Receiver";

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        private readonly ReplaySubject<string> _onEndPointChanged = new ReplaySubject<string>( 1 );
        public IObservable<string> OnEndPointChanged => _onEndPointChanged;

        private readonly ReplaySubject<string> _onAgentTokenChanged = new ReplaySubject<string>( 1 );
        public IObservable<string> OnAgentTokenChanged => _onAgentTokenChanged;

        private readonly ReplaySubject<string> _onStreamKeyChanged = new ReplaySubject<string>( 1 );
        public IObservable<string> OnStreamKeyChanged => _onStreamKeyChanged;

        private readonly Subject<bool> _onConnectionChanged = new Subject<bool>();
        public IObservable<bool> OnConnectionChanged => _onConnectionChanged;

        private readonly Subject<bool> _onStreamingChanged = new Subject<bool>();
        public IObservable<bool> OnStreamingChanged => _onStreamingChanged;

        private readonly Subject<bool> _onRecordingChanged = new Subject<bool>();
        public IObservable<bool> OnRecordingChanged => _onRecordingChanged;

        private readonly ReplaySubject<ObsAgentSettingData> _onSettingChanged = new ReplaySubject<ObsAgentSettingData>( 1 );
        public IObservable<ObsAgentSettingData> OnSettingChanged => _onSettingChanged;

        public bool IsAvailable => true;

        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        private readonly ICryptoKeySettingDomain _cryptoKeySetting;

        private AgentHost _host;
        private bool _isDisposed;

        /// <summary>
        /// 같은 프로세스 안의 Agent에 붙으므로 항상 Loopback 주소를 사용
        /// </summary>
        private static string LocalEndpoint => $"http://127.0.0.1:{AgentHost.AgentPort}";

        public ObsAgentProcessController( ICryptoKeySettingDomain cryptoKeySetting )
        {
            _cryptoKeySetting = cryptoKeySetting;

            // ObsAgentHost는 생성자에서 UnityEngine API를 사용하므로 메인 스레드(Zenject 생성 시점)에서 생성
            _host = new AgentHost( UnityEngine.Application.persistentDataPath, DefaultObsSceneName, DefaultObsSourceName );

            // OBS 창으로 포커스가 이동해도 렌더링 / WebRTC 송신이 멈추지 않도록 함
            UnityEngine.Application.runInBackground = true;

            // Host 로그는 백그라운드 스레드에서도 쌓이므로 메인 스레드(Update)에서 꺼내서 전달
            Observable.EveryUpdate()
                .Subscribe( _ => FlushHostLogs() )
                .AddTo( _disposables );

            _onEndPointChanged.OnNext( LocalEndpoint );
            _onAgentTokenChanged.OnNext( _host.GetConfigSnapshot().agentToken );
            _onStreamKeyChanged.OnNext( PlayerPrefsUtil.GetStringValueByKey( StreamKeyPreferenceKey ) );
            PublishSetting( _host.GetConfigSnapshot() );

            InitializeAsync().Forget();
        }

        /// <summary>
        /// YouTube 인증정보 로드 후 Agent 서버 기동
        /// </summary>
        private async UniTaskVoid InitializeAsync()
        {
            string cryptoKey = _cryptoKeySetting?.CryptoKey;
            string clientId = await _host.LoadYoutubeAuthAsync( cryptoKey );
            if( _isDisposed )
            {
                return;
            }

            if( string.IsNullOrEmpty( clientId ) )
            {
                PublishMessage( $"[Error] {AgentHost.AuthFileName} 로드 실패. YouTube 기능은 사용할 수 없습니다." );
            }

            StartServer();
            PublishMessage( "[SYSTEM] 내장 OBS Agent 준비 완료. Connect로 OBS WebSocket 연결을 확인하세요." );
        }

        private bool StartServer()
        {
            try
            {
                if( _host.IsServerRunning == false )
                {
                    _host.StartOrRestartServer();
                }
                return true;
            }
            catch( Exception exception )
            {
                // 별도 OBS Agent 앱이 같은 PC에서 실행 중이면 포트 충돌이 발생한다
                PublishMessage( $"[Error] 내장 Agent 서버 시작 실패 (Port {AgentHost.AgentPort}) :: {exception.Message}" );
                return false;
            }
        }

        #region IObsAgentControlDomain

        /// <summary>
        /// 내장 Agent 연결 확인 (OBS WebSocket 연결 테스트)
        /// </summary>
        /// <remarks>
        /// 같은 프로세스이므로 endPoint / token 입력값은 사용하지 않고,
        /// 로컬 Endpoint와 Host Token을 View에 다시 반영한다.
        /// </remarks>
        public async UniTask<bool> AgentConnectProcess( string endPoint, string token )
        {
            if( StartServer() == false )
            {
                return false;
            }

            _onEndPointChanged.OnNext( LocalEndpoint );
            _onAgentTokenChanged.OnNext( _host.GetConfigSnapshot().agentToken );

            PublishMessage( "[SYSTEM] 내장 Agent :: OBS WebSocket 연결 확인 중..." );
            bool result = await RunOperationAsync( t => _host.Operations.TestConnectionAsync( t ) );
            if( result == false )
            {
                return false;
            }

            _onConnectionChanged.OnNext( true );
            PublishMessage( $"[SYSTEM] 내장 OBS Agent 연결 성공\nEndpoint: {LocalEndpoint}" );
            return true;
        }

        public async UniTask<bool> StartRecordingProcess()
            => await RunOperationAsync( t => _host.Operations.StartRecordAsync( t ) );

        public async UniTask<bool> StopRecordingProcess()
            => await RunOperationAsync( t => _host.Operations.StopRecordAsync( t ) );

        public async UniTask<bool> StartStreamingProcess()
            => await RunOperationAsync( t => _host.Operations.StartStreamAsync( t ) );

        public async UniTask<bool> StopStreamingProcess()
            => await RunOperationAsync( t => _host.Operations.StopStreamAsync( t ) );

        public UniTask<bool> PrepareYoutubeLiveProcess( YoutubeLivePrepareRequest request )
        {
            if( request == null )
            {
                PublishMessage( "[Error] YouTube 방송 준비 요청이 비어 있습니다." );
                return UniTask.FromResult( false );
            }

            PlayerPrefsUtil.SetStringValueByKey( StreamKeyPreferenceKey, request.streamKey );

            var agentRequest = new AgentYoutubePrepareRequest
            {
                title = request.title,
                width = request.width,
                height = request.height,
                streamKey = request.streamKey
            };
            return UniTask.FromResult( RunYoutubeCommand( () => _host.YoutubeLive.BeginPrepare( agentRequest ) ) );
        }

        public UniTask<bool> StartYoutubeLiveProcess()
            => UniTask.FromResult( RunYoutubeCommand( () => _host.YoutubeLive.BeginStart() ) );

        public UniTask<bool> StopYoutubeLiveProcess()
            => UniTask.FromResult( RunYoutubeCommand( () => _host.YoutubeLive.BeginStop() ) );

        public UniTask<YoutubeLiveStatusResponse> GetYoutubeLiveStatusProcess()
        {
            if( _host?.YoutubeLive == null )
            {
                return UniTask.FromResult<YoutubeLiveStatusResponse>( null );
            }
            return UniTask.FromResult( ToDomain( _host.YoutubeLive.GetStatus() ) );
        }

        #endregion

        #region IObsAgentSettingDomain

        public ObsAgentSettingResult ApplySetting( ObsAgentSettingData data )
        {
            if( _host == null || data == null )
            {
                return ObsAgentSettingResult.Fail( "[Error] 저장할 설정이 없습니다." );
            }

            ObsAgentSettingResult result;
            try
            {
                var settings = new AgentUserSettings
                {
                    obsExecutablePath = data.obsExecutablePath,
                    obsWebSocketPassword = data.obsWebSocketPassword,
                    // Token 은 이 화면에서 편집하지 않으므로 현재 값을 유지
                    agentToken = _host.GetConfigSnapshot().agentToken,
                    obsSceneName = data.obsSceneName,
                    obsSourceName = data.obsSourceName
                };

                // 검증 실패 시 InvalidOperationException
                AgentConfiguration applied = _host.ApplySettings( settings );
                PublishSetting( applied );
                StartServer();

                result = ObsAgentSettingResult.Ok( "[SYSTEM] OBS 설정을 저장했습니다." );
            }
            catch( Exception exception )
            {
                result = ObsAgentSettingResult.Fail( $"[Error] {exception.Message}" );
            }

            PublishMessage( result.message );
            return result;
        }

        public ObsAgentSettingResult RegenerateAgentToken()
        {
            if( _host == null )
            {
                return ObsAgentSettingResult.Fail( "[Error] 내장 Agent가 정리된 상태입니다." );
            }

            ObsAgentSettingResult result;
            try
            {
                string token = _host.RegenerateAgentToken();
                // ObsConfigView 의 Token 칸 갱신
                _onAgentTokenChanged.OnNext( token );
                result = ObsAgentSettingResult.Ok( "[SYSTEM] Agent Token을 재생성했습니다.\nOBS Browser Source 속성에서 '현재 페이지의 캐시 새로 고침'을 눌러주세요." );
            }
            catch( Exception exception )
            {
                result = ObsAgentSettingResult.Fail( $"[Error] {exception.Message}" );
            }

            PublishMessage( result.message );
            return result;
        }

        public async UniTask<ObsAgentSettingResult> LaunchObsProcess()
            => await ExecuteOperationAsync( t => _host.Operations.LaunchObsAsync( t ) );

        #endregion

        #region Private

        /// <summary>
        /// ObsAgentOperations 호출 결과(AgentApiResponse)를 bool 로 변환
        /// </summary>
        private async UniTask<bool> RunOperationAsync( Func<CancellationToken, Task<AgentResponse>> operation )
        {
            ObsAgentSettingResult result = await ExecuteOperationAsync( operation );
            return result.success;
        }

        /// <summary>
        /// ObsAgentOperations 실행 후 결과 메시지를 OnSystemMessageChanged 로 통지
        /// </summary>
        private async UniTask<ObsAgentSettingResult> ExecuteOperationAsync( Func<CancellationToken, Task<AgentResponse>> operation )
        {
            if( _host == null )
            {
                return ObsAgentSettingResult.Fail( "[Error] 내장 Agent가 정리된 상태입니다." );
            }

            ObsAgentSettingResult result;
            try
            {
                AgentResponse response = await operation( _host.LifetimeToken );
                if( response == null )
                {
                    result = ObsAgentSettingResult.Fail( "[Error] 내장 Agent가 올바르지 않은 응답을 반환했습니다." );
                }
                else
                {
                    result = response.success
                        ? ObsAgentSettingResult.Ok( $"[SYSTEM] {response.message}" )
                        : ObsAgentSettingResult.Fail( $"[Error] {response.message}" );
                }
            }
            catch( OperationCanceledException )
            {
                result = ObsAgentSettingResult.Fail( "[SYSTEM] 작업이 취소되었습니다." );
            }
            catch( Exception exception )
            {
                result = ObsAgentSettingResult.Fail( $"[Error] {exception.Message}" );
            }

            PublishMessage( result.message );
            return result;
        }

        /// <summary>
        /// YoutubeLiveCoordinator 명령 실행. (Begin~ 계열은 즉시 반환하고, 진행 상태는 GetStatus 폴링으로 확인)
        /// </summary>
        private bool RunYoutubeCommand( Func<AgentYoutubeStatus> command )
        {
            if( _host?.YoutubeLive == null )
            {
                return false;
            }

            try
            {
                AgentYoutubeStatus status = command();
                if( status != null && status.success == false )
                {
                    PublishMessage( $"[Error] YouTube :: {status.message}" );
                }
                return status != null && status.success;
            }
            catch( Exception exception )
            {
                // 요청값 검증 실패(ValidatePrepareRequest) 등
                PublishMessage( $"[Error] YouTube :: {exception.Message}" );
                return false;
            }
        }

        private static YoutubeLiveStatusResponse ToDomain( AgentYoutubeStatus status )
        {
            if( status == null )
            {
                return null;
            }

            return new YoutubeLiveStatusResponse
            {
                success = status.success,
                state = status.state,
                message = status.message,
                broadcastId = status.broadcastId,
                utcTime = status.utcTime
            };
        }

        private void FlushHostLogs()
        {
            if( _host == null )
            {
                return;
            }

            while( _host.TryDequeueLog( out string message ) )
            {
                Debug.Log( $"[InProcessObsAgent] {message}" );
                _onSystemMessageChanged.OnNext( message );
            }
        }

        private void PublishSetting( AgentConfiguration config )
        {
            if( config == null )
            {
                return;
            }

            _onSettingChanged.OnNext( new ObsAgentSettingData
            {
                obsExecutablePath = config.obsExecutablePath,
                obsWebSocketPassword = config.obsWebSocketPassword,
                obsSceneName = config.youtubeObsSceneName,
                obsSourceName = config.youtubeObsSourceName
            } );
        }

        private void PublishMessage( string message )
        {
            Debug.Log( $"[InProcessObsAgent] {message}" );
            _onSystemMessageChanged.OnNext( message );
        }

        #endregion

        public void Dispose()
        {
            if( _isDisposed )
            {
                return;
            }
            _isDisposed = true;

            _disposables.Dispose();

            // HTTP 서버 정지(포트 해제) 및 YouTube Coordinator 정리
            _host?.Dispose();
            _host = null;
        }
    }
}
#endif
