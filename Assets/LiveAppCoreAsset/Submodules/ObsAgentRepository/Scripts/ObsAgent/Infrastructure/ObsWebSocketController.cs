#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IObsWebSocketDomain 구현체. 
    /// (명령마다 OBS WebSocket 에 연결하여 요청 후 종료)
    /// </summary>
    /// <remarks>
    /// OBS 는 동시에 여러 명령을 받으면 순서가 꼬일 수 있으므로 모든 명령을 하나씩 순서대로 실행.
    /// </remarks>
    public sealed class ObsWebSocketController : IObsWebSocketDomain, IDisposable
    {
        private const int CommandTimeoutSeconds = 10;
        private const int YoutubeOutputTimeoutSeconds = 15;
        private const int MaxSceneNameLength = 256;

        // TODO Data Class에 이관할 것. @Choi 26.12.30
        // YouTube 송출 시 OBS 출력 프레임레이트
        private const int OutputFpsNumerator = 30;
        private const int OutputFpsDenominator = 1;

        private readonly SemaphoreSlim _commandGate = new SemaphoreSlim( 1, 1 );

        public async Task<ObsCommandResult> WaitUntilReadyAsync( ObsConnectionValue connection, TimeSpan timeout, CancellationToken cancellationToken )
        {
            if( IsValidConnection( connection, out string error ) == false )
            {
                return ObsCommandResult.Fail( error );
            }

            bool isReady = await WaitForPortAsync( connection.Host, connection.Port, timeout, cancellationToken );
            if( isReady == false )
            {
                return ObsCommandResult.Fail( "OBS는 실행되었지만 WebSocket 서버가 준비되지 않았습니다. OBS의 도구 > WebSocket 서버 설정을 확인하세요. OBS가 비정상 종료된 뒤 안전 모드 확인창에서 대기 중인지도 확인하세요." );
            }
            return ObsCommandResult.Ok( "OBS WebSocket 서버가 준비되었습니다." );
        }

        public Task<ObsCommandResult> RequestAsync( ObsConnectionValue connection, ObsRequestType requestType, CancellationToken cancellationToken )
        {
            string requestName = requestType.ToString();
            return ExecuteAsync(
                connection,
                CommandTimeoutSeconds,
                ( session, token ) => session.RequestAsync( requestName, token ),
                GetSuccessMessage( requestType ),
                cancellationToken );
        }

        public Task<ObsCommandResult> SetCurrentSceneAsync( ObsConnectionValue connection, string sceneName, CancellationToken cancellationToken )
        {
            if( string.IsNullOrWhiteSpace( sceneName ) )
            {
                return Task.FromResult( ObsCommandResult.Fail( "sceneName이 비어 있습니다." ) );
            }
            if( sceneName.Length > MaxSceneNameLength )
            {
                return Task.FromResult( ObsCommandResult.Fail( $"sceneName은 {MaxSceneNameLength}자를 초과할 수 없습니다." ) );
            }

            string trimmed = sceneName.Trim();
            string requestDataJson = JsonUtility.ToJson( new ObsSceneRequestData { sceneName = trimmed } );
            return ExecuteAsync(
                connection,
                CommandTimeoutSeconds,
                ( session, token ) => session.RequestAsync( "SetCurrentProgramScene", requestDataJson, token ),
                $"OBS 장면을 '{sceneName}'(으)로 변경했습니다.",
                cancellationToken );
        }

        public Task<ObsCommandResult> ApplyYoutubeOutputAsync( ObsConnectionValue connection, ObsYoutubeOutputValue output, CancellationToken cancellationToken )
        {
            if( output == null )
            {
                return Task.FromResult( ObsCommandResult.Fail( "OBS 출력 설정값이 비어 있습니다." ) );
            }

            return ExecuteAsync(
                connection,
                YoutubeOutputTimeoutSeconds,
                ( session, token ) => ApplyYoutubeOutputCoreAsync( session, output, token ),
                $"OBS 출력 설정 완료: {output.Width}x{output.Height}",
                cancellationToken );
        }

        public void Dispose()
        {
            _commandGate.Dispose();
        }

        /// <summary>
        /// 연결 → 명령 → 종료를 순서 보장(_commandGate) 하에 실행
        /// </summary>
        /// <param name="command">연결된 세션과 시간 제한 Token 으로 실행할 명령</param>
        private async Task<ObsCommandResult> ExecuteAsync(
            ObsConnectionValue connection,
            int timeoutSeconds,
            Func<ObsWebSocketSession, CancellationToken, Task> command,
            string successMessage,
            CancellationToken cancellationToken )
        {
            if( IsValidConnection( connection, out string error ) == false )
            {
                return ObsCommandResult.Fail( error );
            }

            await _commandGate.WaitAsync( cancellationToken );
            try
            {
                using( var timeout = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken ) )
                {
                    timeout.CancelAfter( TimeSpan.FromSeconds( timeoutSeconds ) );
                    using( var session = new ObsWebSocketSession( connection.Host, connection.Port, connection.Password ?? string.Empty ) )
                    {
                        await session.ConnectAsync( timeout.Token );
                        await command( session, timeout.Token );
                        await session.CloseAsync( timeout.Token );
                    }
                }
                return ObsCommandResult.Ok( successMessage );
            }
            catch( Exception exception )
            {
                return ObsCommandResult.Fail( exception.Message );
            }
            finally
            {
                _commandGate.Release();
            }
        }


        private static async Task ApplyYoutubeOutputCoreAsync( ObsWebSocketSession session, ObsYoutubeOutputValue output, CancellationToken cancellationToken )
        {
            var videoSettings = new ObsVideoSettingsRequest
            {
                baseWidth = output.Width,
                baseHeight = output.Height,
                outputWidth = output.Width,
                outputHeight = output.Height,
                fpsNumerator = OutputFpsNumerator,
                fpsDenominator = OutputFpsDenominator
            };

            await session.RequestAsync( "SetVideoSettings", JsonUtility.ToJson( videoSettings ), cancellationToken );

            var streamService = new ObsStreamServiceRequest
            {
                streamServiceType = "rtmp_custom",
                streamServiceSettings = new ObsStreamServiceSettings { server = output.RtmpsUrl, key = output.StreamKey }
            };

            await session.RequestAsync( "SetStreamServiceSettings", JsonUtility.ToJson( streamService ), cancellationToken );
            var itemRequest = new ObsSceneItemIdRequest { sceneName = output.SceneName, sourceName = output.SourceName };
            string itemResponseJson = await session.RequestRawAsync( "GetSceneItemId", JsonUtility.ToJson( itemRequest ), cancellationToken );
            ObsSceneItemIdEnvelope envelope = JsonUtility.FromJson<ObsSceneItemIdEnvelope>( itemResponseJson );

            int sceneItemId = envelope?.d?
                .responseData?
                .sceneItemId ?? -1;

            if( sceneItemId < 0 )
            {
                throw new InvalidOperationException( "OBS Browser Source SceneItem을 찾지 못했습니다." );
            }

            var transformRequest = new ObsSceneItemTransformRequest
            {
                sceneName = output.SceneName,
                sceneItemId = sceneItemId,
                sceneItemTransform = new ObsSceneItemTransform
                {
                    positionX = 0,
                    positionY = 0,
                    rotation = 0,
                    // LEFT | TOP
                    alignment = 5,
                    boundsType = "OBS_BOUNDS_SCALE_INNER",
                    boundsAlignment = 0,
                    boundsWidth = output.Width,
                    boundsHeight = output.Height
                }
            };

            await session.RequestAsync( "SetSceneItemTransform", JsonUtility.ToJson( transformRequest ), cancellationToken );
        }

        private static string GetSuccessMessage( ObsRequestType requestType )
        {
            switch( requestType )
            {
                case ObsRequestType.GetVersion:
                    return "OBS WebSocket 연결에 성공했습니다.";
                case ObsRequestType.StartRecord:
                    return "OBS 녹화를 시작했습니다.";
                case ObsRequestType.StopRecord:
                    return "OBS 녹화를 중지했습니다.";
                case ObsRequestType.StartStream:
                    return "OBS 방송을 시작했습니다.";
                case ObsRequestType.StopStream:
                    return "OBS 방송을 중지했습니다.";
                default:
                    return $"{requestType} 요청에 성공했습니다.";
            }
        }

        private static bool IsValidConnection( ObsConnectionValue connection, out string error )
        {
            error = string.Empty;
            if( connection == null || string.IsNullOrWhiteSpace( connection.Host ) )
            {
                error = "OBS WebSocket 접속 정보가 비어 있습니다.";
                return false;
            }
            if( connection.Port < 1 || connection.Port > 65535 )
            {
                error = "OBS WebSocket 포트가 올바르지 않습니다.";
                return false;
            }
            return true;
        }

        private static async Task<bool> WaitForPortAsync(
            string host,
            int port,
            TimeSpan timeout,
            CancellationToken cancellationToken )
        {
            DateTime deadline = DateTime.UtcNow + timeout;
            while( DateTime.UtcNow < deadline )
            {
                cancellationToken.ThrowIfCancellationRequested();
                using( var tcpClient = new TcpClient() )
                {
                    try
                    {
                        Task connectTask = tcpClient.ConnectAsync(host, port);
                        Task delayTask = Task.Delay( TimeSpan.FromMilliseconds(700), cancellationToken);
                        Task completed = await Task.WhenAny( connectTask, delayTask);
                        if( completed == connectTask )
                        {
                            await connectTask;
                            return true;
                        }
                    }
                    catch
                    {
                        // OBS 준비 중에는 접속 실패가 정상.
                    }
                }

                await Task.Delay( TimeSpan.FromMilliseconds( 300 ), cancellationToken );
            }

            return false;
        }

        #region OBS WebSocket Request Data

        [Serializable]
        private sealed class ObsSceneRequestData
        {
            public string sceneName;
        }

        [Serializable]
        private sealed class ObsVideoSettingsRequest
        {
            public int baseWidth;
            public int baseHeight;

            public int outputWidth;
            public int outputHeight;

            public int fpsNumerator;
            public int fpsDenominator;
        }

        [Serializable]
        private sealed class ObsStreamServiceRequest
        {
            public string streamServiceType;
            public ObsStreamServiceSettings streamServiceSettings;
        }

        [Serializable]
        private sealed class ObsStreamServiceSettings
        {
            public string server;
            public string key;
        }

        [Serializable]
        private sealed class ObsSceneItemIdRequest
        {
            public string sceneName;
            public string sourceName;
        }

        [Serializable]
        private sealed class ObsSceneItemTransformRequest
        {
            public string sceneName;
            public int sceneItemId;
            public ObsSceneItemTransform sceneItemTransform;
        }

        [Serializable]
        private sealed class ObsSceneItemTransform
        {
            public float positionX;
            public float positionY;
            public float rotation;
            public int alignment;
            public string boundsType;
            public int boundsAlignment;
            public float boundsWidth;
            public float boundsHeight;
        }

        [Serializable]
        private sealed class ObsSceneItemIdEnvelope
        {
            public ObsSceneItemIdEnvelopeData d;
        }

        [Serializable]
        private sealed class ObsSceneItemIdEnvelopeData
        {
            public ObsSceneItemIdResponseData responseData;
        }

        [Serializable]
        private sealed class ObsSceneItemIdResponseData
        {
            public int sceneItemId;
        }

        #endregion
    }
}
#endif
