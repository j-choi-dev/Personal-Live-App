#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using StudioSystemSDK.Domain;
using System;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// WebRTC Signaling 관련 Application층 구현 클래스
    /// </summary>
    public sealed class VideoSignalingContext : IVideoSignalingContext, IDisposable
    {
        private const string SessionIdParameter = "sessionId";
        private const string OfferType = "offer";
        private const string AnswerType = "answer";

        private readonly IObsAgentConfigDomain _obsAgentConfigDomain;
        private readonly IVideoSessionDomain _videoSessionDomain;
        private readonly IReceiverPageDomain _receiverPageDomain;
        private readonly IObsProcessDomain _obsProcessDomain;
        private readonly IAgentHttpServerDomain _agentHttpServerDomain;
        private readonly IFileSerializeDomain _fileSerializeDomain;

        private readonly object _notifyLock = new object();
        private readonly IDisposable _requestSubscription;

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        public VideoSignalingContext(
            IObsAgentConfigDomain obsAgentConfigDomain,
            IVideoSessionDomain videoSessionDomain,
            IReceiverPageDomain receiverPageDomain,
            IObsProcessDomain obsProcessDomain,
            IAgentHttpServerDomain agentHttpServerDomain,
            IFileSerializeDomain fileSerializeDomain )
        {
            _obsAgentConfigDomain = obsAgentConfigDomain;
            _videoSessionDomain = videoSessionDomain;
            _receiverPageDomain = receiverPageDomain;
            _obsProcessDomain = obsProcessDomain;
            _agentHttpServerDomain = agentHttpServerDomain;
            _fileSerializeDomain = fileSerializeDomain;

            _requestSubscription = _agentHttpServerDomain.OnRequestReceived.Subscribe( OnRequestReceived );
        }

        public void Dispose()
        {
            _requestSubscription?.Dispose();
            _onSystemMessageChanged.OnCompleted();
            _onSystemMessageChanged.Dispose();
        }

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
                _ = Task.Run( () => HandleRequestSafely( request ) );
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
                case AgentApiRoute.Receiver:
                case AgentApiRoute.VideoReset:
                case AgentApiRoute.VideoOfferPost:
                case AgentApiRoute.VideoOfferGet:
                case AgentApiRoute.VideoAnswerPost:
                case AgentApiRoute.VideoAnswerGet:
                    return true;
                default:
                    return false;
            }
        }

        private void HandleRequestSafely( AgentHttpRequestValue request )
        {
            try
            {
                HandleRequest( request );
            }
            catch( InvalidOperationException exception )
            {
                // 요청 내용 오류 (sessionId · SDP · JSON 형식 등)
                RespondError( request.RequestId, 400, exception.Message );
            }
            catch( Exception exception )
            {
                PublishMessage( $"WebRTC 요청 처리 실패: {exception.Message}" );
                RespondError( request.RequestId, 500, exception.Message );
            }
        }

        private void HandleRequest( AgentHttpRequestValue request )
        {
            switch( request.Route )
            {
                case AgentApiRoute.Receiver:
                    HandleReceiver( request );
                    return;

                case AgentApiRoute.VideoReset:
                {
                    VideoSessionRequest body = ParseJsonBody<VideoSessionRequest>( request.Body );
                    string sessionId = NormalizeSessionId( body.sessionId );
                    _videoSessionDomain.Reset( sessionId );
                    PublishMessage( $"WebRTC 세션 초기화: {sessionId}" );
                    RespondOk( request.RequestId, "WebRTC 영상 세션을 초기화했습니다." );
                    return;
                }

                case AgentApiRoute.VideoOfferPost:
                {
                    VideoSessionDescriptionRequest body = ParseJsonBody<VideoSessionDescriptionRequest>( request.Body );
                    RequireDescriptionType( body.type, OfferType );
                    string sessionId = NormalizeSessionId( body.sessionId );
                    _videoSessionDomain.SetOffer( sessionId, body.sdp );
                    PublishMessage( $"WebRTC Offer 등록: {sessionId}, SdpLength={body.sdp?.Length ?? 0}" );
                    RespondOk( request.RequestId, "WebRTC Offer를 등록했습니다." );
                    return;
                }

                case AgentApiRoute.VideoOfferGet:
                {
                    string sessionId = NormalizeSessionId( GetRequiredQueryParameter( request, SessionIdParameter ) );
                    VideoSessionValue value = _videoSessionDomain.GetOffer( sessionId );
                    RespondDescription( request.RequestId, sessionId, OfferType, value, "Offer가 준비되었습니다.", "아직 Offer가 없습니다." );
                    return;
                }

                case AgentApiRoute.VideoAnswerPost:
                {
                    VideoSessionDescriptionRequest body = ParseJsonBody<VideoSessionDescriptionRequest>( request.Body );
                    RequireDescriptionType( body.type, AnswerType );
                    string sessionId = NormalizeSessionId( body.sessionId );
                    _videoSessionDomain.SetAnswer( sessionId, body.sdp );
                    PublishMessage( $"WebRTC Answer 등록: {sessionId}" );
                    RespondOk( request.RequestId, "WebRTC Answer를 등록했습니다." );
                    return;
                }

                case AgentApiRoute.VideoAnswerGet:
                {
                    string sessionId = NormalizeSessionId( GetRequiredQueryParameter( request, SessionIdParameter ) );
                    VideoSessionValue value = _videoSessionDomain.GetAnswer( sessionId );
                    RespondDescription( request.RequestId, sessionId, AnswerType, value, "Answer가 준비되었습니다.", "아직 Answer가 없습니다." );
                    return;
                }
            }
        }

        /// <summary>
        /// OBS Browser Source 용 Receiver 페이지 (PC 로컬 전용, 인증 불필요)
        /// </summary>
        private void HandleReceiver( AgentHttpRequestValue request )
        {
            // 1. 로컬 요청인지 확인
            if( request.IsLoopback == false )
            {
                RespondError( request.RequestId, 403, "Receiver 페이지는 PC 로컬에서만 접근할 수 있습니다." );
                return;
            }

            // 2. sessionId → 3. 현재 Token 으로 페이지 생성 → 4. 응답
            string sessionId = GetRequiredQueryParameter( request, SessionIdParameter );
            string html = _receiverPageDomain.Build( sessionId, _obsAgentConfigDomain.Current.agentToken );
            _agentHttpServerDomain.RespondText( request.RequestId, 200, "text/html; charset=utf-8", html );
        }

        private void RespondDescription( string requestId, string sessionId, string type, VideoSessionValue value, string readyMessage, string emptyMessage )
        {
            var response = new VideoSessionDescriptionResponse
            {
                success = true,
                message = value.HasValue ? readyMessage : emptyMessage,
                hasValue = value.HasValue,
                sessionId = sessionId,
                type = type,
                sdp = value.HasValue ? value.Sdp : string.Empty
            };
            _agentHttpServerDomain.RespondJson( requestId, 200, response );
        }

        private void RespondOk( string requestId, string message )
        {
            _agentHttpServerDomain.RespondJson( requestId, 200, AgentApiResponse.Ok( message, _obsProcessDomain.IsRunning() ) );
        }

        private void RespondError( string requestId, int statusCode, string message )
        {
            _agentHttpServerDomain.RespondJson( requestId, statusCode, AgentApiResponse.Error( message, _obsProcessDomain.IsRunning() ) );
        }

        private T ParseJsonBody<T>( string body ) where T : class
        {
            if( string.IsNullOrWhiteSpace( body ) )
            {
                throw new InvalidOperationException( "요청 JSON 본문이 비어 있습니다." );
            }

            T result = _fileSerializeDomain.DeserializeFromJson<T>( body );
            if( result == null )
            {
                throw new InvalidOperationException( "요청 JSON 형식이 올바르지 않습니다." );
            }
            return result;
        }

        private static string NormalizeSessionId( string sessionId )
        {
            if( VideoSessionValue.TryNormalizeSessionId( sessionId, out string normalized, out string error ) == false )
            {
                throw new InvalidOperationException( error );
            }
            return normalized;
        }

        private static void RequireDescriptionType( string actualType, string expectedType )
        {
            if( string.Equals( actualType, expectedType, StringComparison.OrdinalIgnoreCase ) == false )
            {
                throw new InvalidOperationException( $"SDP type은 '{expectedType}'이어야 합니다." );
            }
        }

        private static string GetRequiredQueryParameter( AgentHttpRequestValue request, string parameterName )
        {
            if( request.Query == null || request.Query.TryGetValue( parameterName, out string value ) == false )
            {
                throw new InvalidOperationException( $"{parameterName} Query Parameter가 없습니다." );
            }
            if( string.IsNullOrWhiteSpace( value ) )
            {
                throw new InvalidOperationException( $"{parameterName} 값이 비어 있습니다." );
            }
            return value;
        }

        private void PublishMessage( string message )
        {
            lock( _notifyLock )
            {
                _onSystemMessageChanged.OnNext( message );
            }
        }
    }
}
#endif
