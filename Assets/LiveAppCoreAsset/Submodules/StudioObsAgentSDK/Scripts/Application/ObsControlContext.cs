#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using System;
using System.Threading;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// OBS 제어 관련 Application층 구현 클래스
    /// </summary>
    public sealed class ObsControlContext : IObsControlContext, IDisposable
    {
        private readonly IObsAgentConfigDomain _obsAgentConfigDomain;
        private readonly IObsProcessDomain _obsProcessDomain;
        private readonly IObsWebSocketDomain _obsWebSocketDomain;
        private readonly IAgentHttpServerDomain _agentHttpServerDomain;

        // 실행 → 대기 → 초기 명령 순서가 다른 명령과 섞이지 않도록 직렬화
        private readonly SemaphoreSlim _operationGate = new SemaphoreSlim( 1, 1 );
        private readonly CancellationTokenSource _lifetimeCancellation = new CancellationTokenSource();
        private readonly object _notifyLock = new object();
        private readonly IDisposable _requestSubscription;

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        public bool IsObsRunning => _obsProcessDomain.IsRunning();

        public ObsControlContext(
            IObsAgentConfigDomain obsAgentConfigDomain,
            IObsProcessDomain obsProcessDomain,
            IObsWebSocketDomain obsWebSocketDomain,
            IAgentHttpServerDomain agentHttpServerDomain )
        {
            _obsAgentConfigDomain = obsAgentConfigDomain;
            _obsProcessDomain = obsProcessDomain;
            _obsWebSocketDomain = obsWebSocketDomain;
            _agentHttpServerDomain = agentHttpServerDomain;

            _requestSubscription = _agentHttpServerDomain.OnRequestReceived.Subscribe( OnRequestReceived );
        }

        public async Task<ObsCommandResult> LaunchObsAsync( CancellationToken cancellationToken )
        {
            ObsLaunchOutcome outcome = await LaunchObsCoreAsync( cancellationToken );
            return outcome.Result;
        }

        public async Task<ObsCommandResult> RequestAsync( ObsRequestType requestType, CancellationToken cancellationToken )
        {
            await _operationGate.WaitAsync( cancellationToken );
            try
            {
                ObsConnectionValue connection = CreateConnection( _obsAgentConfigDomain.Current );
                ObsCommandResult result = await _obsWebSocketDomain.RequestAsync( connection, requestType, cancellationToken );
                PublishMessage( result.IsSuccess ? result.Message : $"{requestType} 실패: {result.Message}" );
                return result;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        public void Dispose()
        {
            _requestSubscription?.Dispose();
            _lifetimeCancellation.Cancel();
            _lifetimeCancellation.Dispose();
            _onSystemMessageChanged.OnCompleted();
            _onSystemMessageChanged.Dispose();
        }

        private async Task<ObsLaunchOutcome> LaunchObsCoreAsync( CancellationToken cancellationToken )
        {
            await _operationGate.WaitAsync( cancellationToken );
            try
            {
                // 1. 현재 설정 → 경로 · 연결 정보
                ObsAgentConfiguration config = _obsAgentConfigDomain.Current;
                ObsConnectionValue connection = CreateConnection( config );

                // 2. 실행 여부 확인 → 3. 실행 → 4. WebSocket 서버 준비 대기
                bool launched = false;
                if( _obsProcessDomain.IsRunning() == false )
                {
                    ObsCommandResult launchResult = await _obsProcessDomain.LaunchAsync( CreateLaunchValue( config ), cancellationToken );
                    if( launchResult.IsSuccess == false )
                    {
                        return Failed( launchResult.Message );
                    }

                    PublishMessage( "OBS WebSocket 서버가 준비될 때까지 기다립니다." );
                    ObsCommandResult readyResult = await _obsWebSocketDomain.WaitUntilReadyAsync(
                        connection,
                        TimeSpan.FromSeconds( ObsAgentConstValue.ObsReadyTimeoutSeconds ),
                        cancellationToken );
                    if( readyResult.IsSuccess == false )
                    {
                        return Failed( readyResult.Message );
                    }
                    launched = true;
                }
                PublishMessage( launched ? "OBS 프로세스를 새로 실행했습니다." : "OBS가 이미 실행 중입니다." );

                // 5. 연결 확인 겸 초기 명령 (장면은 이미 실행 중인 OBS 에도 적용)
                ObsCommandResult commandResult;
                if( config.setSceneAfterLaunch && string.IsNullOrWhiteSpace( config.defaultSceneName ) == false )
                {
                    commandResult = await _obsWebSocketDomain.SetCurrentSceneAsync( connection, config.defaultSceneName, cancellationToken );
                }
                else
                {
                    commandResult = await _obsWebSocketDomain.RequestAsync( connection, ObsRequestType.GetVersion, cancellationToken );
                }
                if( commandResult.IsSuccess == false )
                {
                    return Failed( commandResult.Message );
                }

                // 자동 녹화 / 방송은 새로 실행한 경우에만 수행 (이미 실행 중일 때는 별도 API 로 명시적으로 제어)
                if( launched && config.startRecordingAfterLaunch )
                {
                    commandResult = await _obsWebSocketDomain.RequestAsync( connection, ObsRequestType.StartRecord, cancellationToken );
                    if( commandResult.IsSuccess == false )
                    {
                        return Failed( commandResult.Message );
                    }
                }
                if( launched && config.startStreamingAfterLaunch )
                {
                    commandResult = await _obsWebSocketDomain.RequestAsync( connection, ObsRequestType.StartStream, cancellationToken );
                    if( commandResult.IsSuccess == false )
                    {
                        return Failed( commandResult.Message );
                    }
                }

                string message = launched ? "OBS를 실행하고 초기 설정을 적용했습니다." : "실행 중인 OBS에 설정을 적용했습니다.";
                return new ObsLaunchOutcome( ObsCommandResult.Ok( message ), launched );
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private ObsLaunchOutcome Failed( string message )
        {
            PublishMessage( $"OBS 실행 실패: {message}" );
            return new ObsLaunchOutcome( ObsCommandResult.Fail( message ), false );
        }

        #region HTTP Request

        /// <remarks>
        /// 서버는 통지를 직렬화하므로 여기서는 담당 경로인지만 판단하고 처리는 Thread Pool로 이관.
        /// (서버 구독이 끊기지 않도록 모든 예외를 이 곳에서 처리.)
        /// </remarks>
        private void OnRequestReceived( AgentHttpRequestValue request )
        {
            try
            {
                if( IsTargetRoute( request.Route ) == false )
                {
                    return;
                }
                _ = Task.Run( () => HandleRequestSafelyAsync( request ) );
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
            }
        }

        private static bool IsTargetRoute( AgentApiRoute route )
        {
            switch( route )
            {
                case AgentApiRoute.Health:
                case AgentApiRoute.ObsLaunch:
                case AgentApiRoute.ObsTest:
                case AgentApiRoute.ObsRecordStart:
                case AgentApiRoute.ObsRecordStop:
                case AgentApiRoute.ObsStreamStart:
                case AgentApiRoute.ObsStreamStop:
                    return true;
                default:
                    return false;
            }
        }

        private async Task HandleRequestSafelyAsync( AgentHttpRequestValue request )
        {
            try
            {
                await HandleRequestAsync( request );
            }
            catch( Exception exception )
            {
                PublishMessage( $"OBS 요청 처리 실패: {exception.Message}" );
                RespondJson( request.RequestId, 500, AgentApiResponse.Error( exception.Message, _obsProcessDomain.IsRunning() ) );
            }
        }

        private async Task HandleRequestAsync( AgentHttpRequestValue request )
        {
            CancellationToken cancellationToken = _lifetimeCancellation.Token;
            switch( request.Route )
            {
                case AgentApiRoute.Health:
                    RespondJson( request.RequestId, 200, AgentApiResponse.Ok( "OBS Agent가 실행 중입니다.", _obsProcessDomain.IsRunning() ) );
                    return;

                case AgentApiRoute.ObsLaunch:
                {
                    ObsLaunchOutcome outcome = await LaunchObsCoreAsync( cancellationToken );
                    AgentApiResponse response = outcome.Result.IsSuccess
                        ? AgentApiResponse.Ok( outcome.Result.Message, true, outcome.Launched )
                        : AgentApiResponse.Error( outcome.Result.Message, _obsProcessDomain.IsRunning() );
                    RespondJson( request.RequestId, outcome.Result.IsSuccess ? 200 : 500, response );
                    return;
                }

                default:
                {
                    ObsCommandResult result = await RequestAsync( ToRequestType( request.Route ), cancellationToken );
                    AgentApiResponse response = result.IsSuccess
                        ? AgentApiResponse.Ok( result.Message, true )
                        : AgentApiResponse.Error( result.Message, _obsProcessDomain.IsRunning() );
                    RespondJson( request.RequestId, result.IsSuccess ? 200 : 500, response );
                    return;
                }
            }
        }

        private static ObsRequestType ToRequestType( AgentApiRoute route )
        {
            switch( route )
            {
                case AgentApiRoute.ObsTest:
                    return ObsRequestType.GetVersion;
                case AgentApiRoute.ObsRecordStart:
                    return ObsRequestType.StartRecord;
                case AgentApiRoute.ObsRecordStop:
                    return ObsRequestType.StopRecord;
                case AgentApiRoute.ObsStreamStart:
                    return ObsRequestType.StartStream;
                case AgentApiRoute.ObsStreamStop:
                    return ObsRequestType.StopStream;
                default:
                    throw new ArgumentOutOfRangeException( nameof( route ), route, null );
            }
        }

        private void RespondJson( string requestId, int statusCode, AgentApiResponse response )
        {
            _agentHttpServerDomain.RespondJson( requestId, statusCode, response );
        }

        #endregion

        private static ObsConnectionValue CreateConnection( ObsAgentConfiguration config )
        {
            return new ObsConnectionValue
            {
                Host = ObsAgentConstValue.ObsWebSocketHost,
                Port = config.obsWebSocketPort,
                Password = config.obsWebSocketPassword ?? string.Empty
            };
        }

        private static ObsLaunchValue CreateLaunchValue( ObsAgentConfiguration config )
        {
            return new ObsLaunchValue
            {
                ExecutablePath = config.obsExecutablePath,
                ProfileName = config.profileName,
                SceneCollectionName = config.sceneCollectionName,
                DefaultSceneName = config.defaultSceneName,
                MinimizeToTray = config.minimizeToTray
            };
        }

        private void PublishMessage( string message )
        {
            lock( _notifyLock )
            {
                _onSystemMessageChanged.OnNext( message );
            }
        }

        /// <summary>
        /// OBS 실행 결과 + 새로 실행했는지 여부 (HTTP 응답의 launched 용, 이 Context 내부 전용)
        /// </summary>
        private readonly struct ObsLaunchOutcome
        {
            public readonly ObsCommandResult Result;
            public readonly bool Launched;

            public ObsLaunchOutcome( ObsCommandResult result, bool launched )
            {
                Result = result;
                Launched = launched;
            }
        }
    }
}
#endif
