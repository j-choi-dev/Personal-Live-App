#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IAgentHttpServerDomain 구현체
    /// </summary>
    /// <remarks>
    /// TCP 수신 → HTTP 파싱 → 인증 / 경로 판별 → 요청 통지 → Context 의 응답을 기다려 전송
    /// 연결 1개당 요청 1개를 처리 (Connection: close).
    /// 통지한 요청은 Context 가 RespondJson / RespondText 를 호출할 때까지 연결을 유지하며,
    /// 구독자가 없으면 503, ResponseTimeoutSeconds 안에 응답이 없으면 500 으로 직접 응답한다.
    /// </remarks>
    public sealed class AgentHttpServerInfrastructure : IAgentHttpServerDomain, IDisposable
    {
        private const int MaxRequestBytes = 384 * 1024;
        private const int MaxBodyBytes = 256 * 1024;

        // TODO Data Class로 뺄 것. @Choi 26.12.30
        // YouTube 준비처럼 오래 걸리는 작업도 Context 가 먼저 응답하고 백그라운드로 진행하므로 60초면 충분할 듯...
        private const int ResponseTimeoutSeconds = 60;

        private readonly Subject<AgentHttpRequestValue> _onRequestReceived = new Subject<AgentHttpRequestValue>();

        // Thread Pool 에서 동시에 OnNext 가 호출되지 않도록 직렬화
        private readonly object _notifyLock = new object();

        private readonly ConcurrentDictionary<string, TaskCompletionSource<PendingResponse>> _pendingResponses =
            new ConcurrentDictionary<string, TaskCompletionSource<PendingResponse>>( StringComparer.Ordinal );

        private TcpListener _listener;
        private CancellationTokenSource _cancellation;
        private Task _acceptLoop;

        private volatile string _accessToken = string.Empty;

        public bool IsRunning => _listener != null &&
            _cancellation != null &&
            !_cancellation.IsCancellationRequested;

        public IObservable<AgentHttpRequestValue> OnRequestReceived => _onRequestReceived;

        public bool Start( AgentServerValue value )
        {
            if( IsRunning )
            {
                return true;
            }
            if( value == null )
            {
                return false;
            }

            IPAddress bindAddress = value.BindLoopbackOnly ? IPAddress.Loopback : IPAddress.Any;
            try
            {
                UpdateAccessToken( value.AccessToken );

                _cancellation = new CancellationTokenSource();
                _listener = new TcpListener( bindAddress, value.Port );

                _listener.Start();

                _acceptLoop = Task.Run( () => AcceptLoopAsync( _cancellation.Token ) );

                Debug.Log( $"Agent HTTP 서버 시작: {bindAddress}:{value.Port}" );
                return true;
            }
            catch( Exception exception )
            {
                Debug.LogException( exception );
                _listener = null;
                _cancellation?.Dispose();
                _cancellation = null;
                _acceptLoop = null;
                return false;
            }
        }

        public void Stop()
        {
            if( !IsRunning )
            {
                return;
            }

            try
            {
                _cancellation.Cancel();
                _listener.Stop();
            }
            catch
            {
                // 종료 과정의 소켓 예외는 무시한다.
            }
            finally
            {
                _listener = null;
                _cancellation.Dispose();
                _cancellation = null;
                _acceptLoop = null;
            }
            Debug.Log( "Agent HTTP 서버를 중지했습니다." );
        }

        public void UpdateAccessToken( string accessToken )
        {
            _accessToken = accessToken ?? string.Empty;
        }

        public void RespondJson<T>( string requestId, int statusCode, T body )
        {
            string json = JsonUtility.ToJson( body );
            Complete( requestId, statusCode, "application/json; charset=utf-8", json );
        }

        public void RespondText( string requestId, int statusCode, string contentType, string text )
        {
            Complete( requestId, statusCode, contentType, text );
        }

        public void Dispose()
        {
            Stop();
            _onRequestReceived.OnCompleted();
            _onRequestReceived.Dispose();
        }

        private void Complete( string requestId, int statusCode, string contentType, string text )
        {
            if( string.IsNullOrEmpty( requestId ) )
            {
                return;
            }
            // 이미 시간 초과 등으로 끝난 요청이면 무시
            if( _pendingResponses.TryRemove( requestId, out TaskCompletionSource<PendingResponse> pending ) == false )
            {
                return;
            }

            pending.TrySetResult( new PendingResponse
            {
                StatusCode = statusCode,
                ContentType = contentType,
                Text = text
            } );
        }

        private async Task AcceptLoopAsync( CancellationToken cancellationToken )
        {
            while( !cancellationToken.IsCancellationRequested )
            {
                TcpClient client = null;
                try
                {
                    client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run( () => HandleClientSafelyAsync( client, cancellationToken ), cancellationToken );
                }
                catch( ObjectDisposedException )
                {
                    break;
                }
                catch( SocketException ) when( cancellationToken.IsCancellationRequested )
                {
                    break;
                }
                catch( Exception exception )
                {
                    client?.Dispose();
                    Debug.LogWarning( $"클라이언트 수락 실패: {exception.Message}" );

                    await Task.Delay( 300, cancellationToken );
                }
            }
        }

        private async Task HandleClientSafelyAsync( TcpClient client, CancellationToken cancellationToken )
        {
            using( client )
            {
                try
                {
                    client.NoDelay = true;

                    using( NetworkStream stream = client.GetStream() )
                    {
                        HttpRequestData request = await ReadRequestAsync( stream, cancellationToken );
                        IPEndPoint remoteEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
                        request.RemoteAddress = remoteEndPoint?.Address;

                        PendingResponse response = await HandleRequestAsync( request, cancellationToken );
                        await WriteTextAsync( stream, response.StatusCode, response.ContentType, response.Text, cancellationToken );
                    }
                }
                catch( OperationCanceledException )
                {
                    // 서버 종료
                }
                catch( Exception exception )
                {
                    Debug.LogWarning( $"HTTP 요청 처리 실패: {exception.Message}" );
                    try
                    {
                        using( NetworkStream stream = client.GetStream() )
                        {
                            PendingResponse error = CreateErrorResponse( 500, exception.Message );
                            await WriteTextAsync( stream, error.StatusCode, error.ContentType, error.Text, CancellationToken.None );
                        }
                    }
                    catch
                    {
                        // 응답 자체가 실패한 경우 무시한다.
                    }
                }
            }
        }

        private async Task<PendingResponse> HandleRequestAsync( HttpRequestData request, CancellationToken cancellationToken )
        {
            // CORS Preflight 는 프로토콜 처리이므로 통지하지 않고 바로 응답
            if( request.Method == "OPTIONS" )
            {
                return new PendingResponse { StatusCode = 204, ContentType = "text/plain; charset=utf-8", Text = string.Empty };
            }

            var value = new AgentHttpRequestValue
            {
                RequestId = Guid.NewGuid().ToString( "N" ),
                Route = ResolveRoute( request ),
                Body = request.Body ?? string.Empty,
                Query = ParseQuery( request.Path ),
                IsLoopback = request.RemoteAddress != null && IPAddress.IsLoopback( request.RemoteAddress )
            };

            var pending = new TaskCompletionSource<PendingResponse>( TaskCreationOptions.RunContinuationsAsynchronously );
            _pendingResponses[value.RequestId] = pending;
            try
            {
                bool isNotified = false;
                lock( _notifyLock )
                {
                    if( _onRequestReceived.HasObservers )
                    {
                        _onRequestReceived.OnNext( value );
                        isNotified = true;
                    }
                }
                if( isNotified == false )
                {
                    return CreateErrorResponse( 503, "요청을 처리할 준비가 되지 않았습니다." );
                }

                using( var timeout = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken ) )
                {
                    timeout.CancelAfter( TimeSpan.FromSeconds( ResponseTimeoutSeconds ) );
                    using( timeout.Token.Register( () => pending.TrySetCanceled() ) )
                    {
                        try
                        {
                            return await pending.Task;
                        }
                        catch( OperationCanceledException ) when( cancellationToken.IsCancellationRequested == false )
                        {
                            return CreateErrorResponse( 500, "요청 처리 시간이 초과되었습니다." );
                        }
                    }
                }
            }
            finally
            {
                _pendingResponses.TryRemove( value.RequestId, out _ );
            }
        }

        private AgentApiRoute ResolveRoute( HttpRequestData request )
        {
            string path = NormalizePath( request.Path );
            string method = request.Method;

            // 인증 불필요
            if( method == "GET" && path == "/health" )
            {
                return AgentApiRoute.Health;
            }
            if( method == "GET" && path == "/video/receiver" )
            {
                return AgentApiRoute.Receiver;
            }

            if( IsAuthorized( request ) == false )
            {
                return AgentApiRoute.Unauthorized;
            }

            if( method == "POST" )
            {
                switch( path )
                {
                    case "/api/youtube/live/prepare":
                        return AgentApiRoute.YoutubePrepare;
                    case "/api/youtube/live/start":
                        return AgentApiRoute.YoutubeStart;
                    case "/api/youtube/live/stop":
                        return AgentApiRoute.YoutubeStop;
                    case "/api/video/session/reset":
                        return AgentApiRoute.VideoReset;
                    case "/api/video/offer":
                        return AgentApiRoute.VideoOfferPost;
                    case "/api/video/answer":
                        return AgentApiRoute.VideoAnswerPost;
                    case "/api/obs/launch":
                        return AgentApiRoute.ObsLaunch;
                    case "/api/obs/test":
                        return AgentApiRoute.ObsTest;
                    case "/api/obs/record/start":
                        return AgentApiRoute.ObsRecordStart;
                    case "/api/obs/record/stop":
                        return AgentApiRoute.ObsRecordStop;
                    case "/api/obs/stream/start":
                        return AgentApiRoute.ObsStreamStart;
                    case "/api/obs/stream/stop":
                        return AgentApiRoute.ObsStreamStop;
                }
            }
            else if( method == "GET" )
            {
                switch( path )
                {
                    case "/api/youtube/live/status":
                        return AgentApiRoute.YoutubeStatus;
                    case "/api/video/offer":
                        return AgentApiRoute.VideoOfferGet;
                    case "/api/video/answer":
                        return AgentApiRoute.VideoAnswerGet;
                }
            }

            return IsKnownApiPath( path ) ? AgentApiRoute.MethodNotAllowed : AgentApiRoute.NotFound;
        }

        private bool IsAuthorized( HttpRequestData request )
        {
            string accessToken = _accessToken;
            if( string.IsNullOrWhiteSpace( accessToken ) )
            {
                return false;
            }
            if( !request.Headers.TryGetValue( "Authorization", out string authorization ) )
            {
                return false;
            }
            string expected = $"Bearer {accessToken}";
            return FixedTimeEquals( authorization, expected );
        }

        /// <summary>
        /// Query 문자열을 이름 → 값으로 변환 (URL Decode, 같은 이름은 처음 값만 사용)
        /// </summary>
        private static IReadOnlyDictionary<string, string> ParseQuery( string rawPath )
        {
            var result = new Dictionary<string, string>( StringComparer.Ordinal );
            if( string.IsNullOrWhiteSpace( rawPath ) )
            {
                return result;
            }

            int queryIndex = rawPath.IndexOf( '?' );
            if( queryIndex < 0 || queryIndex >= rawPath.Length - 1 )
            {
                return result;
            }

            string[] pairs = rawPath.Substring( queryIndex + 1 ).Split( '&' );
            foreach( string pair in pairs )
            {
                if( string.IsNullOrWhiteSpace( pair ) )
                {
                    continue;
                }

                int separatorIndex = pair.IndexOf( '=' );
                string encodedName = separatorIndex >= 0
                    ? pair.Substring( 0, separatorIndex )
                    : pair;

                string encodedValue = separatorIndex >= 0
                    ? pair.Substring( separatorIndex + 1 )
                    : string.Empty;

                string name = WebUtility.UrlDecode( encodedName );
                if( string.IsNullOrEmpty( name ) || result.ContainsKey( name ) )
                {
                    continue;
                }
                result[name] = WebUtility.UrlDecode( encodedValue ) ?? string.Empty;
            }
            return result;
        }

        /// <summary>
        /// 서버가 직접 응답해야 하는 경우의 JSON (기존 AgentApiResponse 와 같은 형태)
        /// </summary>
        private static PendingResponse CreateErrorResponse( int statusCode, string message )
        {
            var body = new ServerErrorResponse
            {
                success = false,
                message = message,
                obsRunning = false,
                launched = false,
                utcTime = DateTime.UtcNow.ToString( "O" )
            };
            return new PendingResponse
            {
                StatusCode = statusCode,
                ContentType = "application/json; charset=utf-8",
                Text = JsonUtility.ToJson( body )
            };
        }

        private static async Task<HttpRequestData> ReadRequestAsync( NetworkStream stream, CancellationToken cancellationToken )
        {
            byte[] readBuffer = new byte[4096];
            using( var memory = new MemoryStream() )
            {
                int headerEnd = -1;
                int contentLength = 0;
                while( true )
                {
                    int read = await stream.ReadAsync( readBuffer, 0, readBuffer.Length, cancellationToken);
                    if( read <= 0 )
                    {
                        throw new IOException( "HTTP 요청 연결이 종료되었습니다." );
                    }
                    memory.Write( readBuffer, 0, read );
                    if( memory.Length > MaxRequestBytes )
                    {
                        throw new InvalidOperationException( "HTTP 요청이 허용 크기를 초과했습니다." );
                    }

                    byte[] current = memory.ToArray();

                    if( headerEnd < 0 )
                    {
                        headerEnd = FindHeaderEnd( current );

                        if( headerEnd >= 0 )
                        {
                            string headerText = Encoding.ASCII.GetString( current, 0, headerEnd);
                            contentLength = ParseContentLength( headerText );

                            if( contentLength > MaxBodyBytes )
                            {
                                throw new InvalidOperationException( "HTTP 요청 본문이 허용 크기를 초과했습니다." );
                            }
                        }
                    }

                    if( headerEnd >= 0 && memory.Length >= headerEnd + 4 + contentLength )
                    {
                        break;
                    }
                }

                byte[] requestBytes = memory.ToArray();
                string headersText = Encoding.ASCII.GetString( requestBytes, 0, headerEnd);

                HttpRequestData request = ParseHeaders(headersText);
                if( contentLength > 0 )
                {
                    request.Body = Encoding.UTF8.GetString( requestBytes, headerEnd + 4, contentLength );
                }
                else
                {
                    request.Body = string.Empty;
                }
                return request;
            }
        }

        private static HttpRequestData ParseHeaders( string headersText )
        {
            string[] lines = headersText.Split( new[] { "\r\n" }, StringSplitOptions.None);
            if( lines.Length == 0 )
            {
                throw new InvalidOperationException( "HTTP 요청 줄이 없습니다." );
            }
            string[] requestLine = lines[0].Split(' ');
            if( requestLine.Length < 2 )
            {
                throw new InvalidOperationException( "HTTP 요청 줄이 올바르지 않습니다." );
            }

            var request = new HttpRequestData
            {
                Method = requestLine[0].ToUpperInvariant(),
                Path = requestLine[1],
                Headers = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase)
            };

            for( int index = 1; index < lines.Length; index++ )
            {
                string line = lines[index];
                int separator = line.IndexOf(':');

                if( separator <= 0 )
                {
                    continue;
                }

                string name = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                request.Headers[name] = value;
            }
            return request;
        }

        private static int ParseContentLength( string headersText )
        {
            string[] lines = headersText.Split( new[] { "\r\n" }, StringSplitOptions.None);

            foreach( string line in lines )
            {
                int separator = line.IndexOf(':');

                if( separator <= 0 )
                {
                    continue;
                }

                string name = line.Substring(0, separator).Trim();

                if( !name.Equals( "Content-Length", StringComparison.OrdinalIgnoreCase ) )
                {
                    continue;
                }

                string value = line.Substring(separator + 1).Trim();

                if( !int.TryParse( value, out int length ) || length < 0 )
                {
                    throw new InvalidOperationException( "Content-Length가 올바르지 않습니다." );
                }

                return length;
            }

            return 0;
        }

        private static int FindHeaderEnd( byte[] bytes )
        {
            for( int index = 0; index <= bytes.Length - 4; index++ )
            {
                if( bytes[index] == '\r' &&
                    bytes[index + 1] == '\n' &&
                    bytes[index + 2] == '\r' &&
                    bytes[index + 3] == '\n' )
                {
                    return index;
                }
            }

            return -1;
        }

        private static async Task WriteTextAsync( NetworkStream stream, int statusCode, string contentType, string text, CancellationToken cancellationToken )
        {
            byte[] body = Encoding.UTF8.GetBytes( text ?? string.Empty );

            string headers = $"HTTP/1.1 {statusCode} " + 
                $"{GetStatusText(statusCode)}\r\n" + 
                $"Content-Type: {contentType}\r\n" +
                $"Content-Length: {body.Length}\r\n" +
                "Connection: close\r\n" +
                "Cache-Control: no-store\r\n" +
                "Access-Control-Allow-Origin: *\r\n" +
                "Access-Control-Allow-Methods: " +
                "GET, POST, OPTIONS\r\n" +
                "Access-Control-Allow-Headers: " +
                "Authorization, Content-Type\r\n" +
                "X-Content-Type-Options: nosniff\r\n" +
                "\r\n";

            byte[] headerBytes = Encoding.ASCII.GetBytes( headers );

            await stream.WriteAsync( headerBytes, 0, headerBytes.Length, cancellationToken );
            await stream.WriteAsync( body, 0, body.Length, cancellationToken );
        }

        private static string NormalizePath( string path )
        {
            if( string.IsNullOrWhiteSpace( path ) )
            {
                return "/";
            }
            int queryIndex = path.IndexOf('?');
            string result = queryIndex >= 0 ? path.Substring( 0, queryIndex ) : path;
            if( result.Length > 1 )
            {
                result = result.TrimEnd( '/' );
            }
            return result.ToLowerInvariant();
        }

        private static string GetStatusText( int statusCode )
        {
            switch( statusCode )
            {
                case 200:
                    return "OK";
                case 204:
                    return "No Content";
                case 400:
                    return "Bad Request";
                case 401:
                    return "Unauthorized";
                case 403:
                    return "Forbidden";
                case 404:
                    return "Not Found";
                case 405:
                    return "Method Not Allowed";
                case 500:
                    return "Internal Server Error";
                case 503:
                    return "Service Unavailable";
                default:
                    return "Response";
            }
        }

        private static bool FixedTimeEquals( string first, string second )
        {
            if( first == null || second == null )
            {
                return false;
            }

            byte[] firstBytes = Encoding.UTF8.GetBytes(first);
            byte[] secondBytes = Encoding.UTF8.GetBytes(second);
            if( firstBytes.Length != secondBytes.Length )
            {
                return false;
            }

            int difference = 0;
            for( int index = 0; index < firstBytes.Length; index++ )
            {
                difference |=
                    firstBytes[index] ^
                    secondBytes[index];
            }

            return difference == 0;
        }

        private static bool IsKnownApiPath( string path )
        {
            switch( path )
            {
                // YouTube
                case "/api/youtube/live/prepare":
                case "/api/youtube/live/start":
                case "/api/youtube/live/stop":
                case "/api/youtube/live/status":

                // WebRTC
                case "/api/video/session/reset":
                case "/api/video/offer":
                case "/api/video/answer":

                // OBS
                case "/api/obs/launch":
                case "/api/obs/test":
                case "/api/obs/record/start":
                case "/api/obs/record/stop":
                case "/api/obs/stream/start":
                case "/api/obs/stream/stop":
                    return true;

                default:
                    return false;
            }
        }

        private sealed class HttpRequestData
        {
            public string Method;
            public string Path;
            public string Body;
            public Dictionary<string, string> Headers;
            public IPAddress RemoteAddress;
        }

        private sealed class PendingResponse
        {
            public int StatusCode;
            public string ContentType;
            public string Text;
        }

        [Serializable]
        private sealed class ServerErrorResponse
        {
            public bool success;
            public string message;
            public bool obsRunning;
            public bool launched;
            public string utcTime;
        }
    }
}
#endif
