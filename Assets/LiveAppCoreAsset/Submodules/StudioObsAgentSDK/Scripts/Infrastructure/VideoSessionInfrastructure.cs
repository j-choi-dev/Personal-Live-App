#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace StudioObsAgentSDK.Infrastructure
{
    /// <summary>
    /// IVideoSessionDomain 구현체. 
    /// (WebRTC Offer와 Answer를 sessionId별로 메모리에 보관)
    /// </summary>
    /// <remarks>Unity GameObject 또는 Component를 생성하지 않으며, 별도의 Background Thread도 생성하지 않음.</remarks>
    public sealed class VideoSessionInfrastructure : IVideoSessionDomain
    {
        // SDP가 비정상적으로 커져 Agent 메모리를 소모하지 않도록 제한한다.
        private const int MaxSdpCharacterCount = 256 * 1024;
        private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);
        private readonly ConcurrentDictionary<string, SessionState> _sessions = new ConcurrentDictionary<string, SessionState>( StringComparer.Ordinal );

        private int _operationCount;

        public void Reset( string sessionId )
        {
            string normalizedSessionId = NormalizeSessionId( sessionId );
            _sessions[normalizedSessionId] = new SessionState();
            CleanupExpiredSessionsIfNeeded();
        }

        public void SetOffer( string sessionId, string sdp )
        {
            string normalizedSessionId = NormalizeSessionId( sessionId );
            ValidateSdp( sdp, "Offer" );
            SessionState state = _sessions.GetOrAdd( normalizedSessionId, _ => new SessionState() );

            lock( state.Gate )
            {
                state.OfferSdp = sdp;
                state.OfferUpdatedUtc = DateTime.UtcNow;

                // 새로운 Offer가 등록되면 이전 Answer는 더 이상 유효하지 않음.
                state.AnswerSdp = null;
                state.AnswerUpdatedUtc = null;
                state.LastTouchedUtc = DateTime.UtcNow;
            }
            CleanupExpiredSessionsIfNeeded();
        }

        public void SetAnswer( string sessionId, string sdp )
        {
            string normalizedSessionId = NormalizeSessionId( sessionId );

            ValidateSdp( sdp, "Answer" );

            if( !_sessions.TryGetValue( normalizedSessionId, out SessionState state ) )
            {
                throw new InvalidOperationException( "해당 WebRTC 세션이 존재하지 않습니다. 먼저 세션을 초기화해야 합니다." );
            }

            lock( state.Gate )
            {
                if( string.IsNullOrWhiteSpace( state.OfferSdp ) )
                {
                    throw new InvalidOperationException( "Offer가 등록되지 않은 세션에는 Answer를 등록할 수 없습니다." );
                }

                state.AnswerSdp = sdp;
                state.AnswerUpdatedUtc = DateTime.UtcNow;
                state.LastTouchedUtc = DateTime.UtcNow;
            }

            CleanupExpiredSessionsIfNeeded();
        }

        public VideoSessionValue GetOffer( string sessionId )
        {
            string normalizedSessionId = NormalizeSessionId( sessionId );
            VideoSessionValue result = GetDescription( normalizedSessionId, true );
            CleanupExpiredSessionsIfNeeded();
            return result;
        }

        public VideoSessionValue GetAnswer( string sessionId )
        {
            string normalizedSessionId = NormalizeSessionId( sessionId );

            VideoSessionValue result = GetDescription( normalizedSessionId, false );

            CleanupExpiredSessionsIfNeeded();

            return result;
        }

        public void Clear()
        {
            _sessions.Clear();
        }

        /// <summary>
        /// 정규화된 sessionId 를 받는 것이 원칙이지만, 잘못된 값이 들어와도 저장소가 오염되지 않도록 한 번 더 확인
        /// </summary>
        private static string NormalizeSessionId( string sessionId )
        {
            if( VideoSessionValue.TryNormalizeSessionId( sessionId, out string normalized, out string error ) == false )
            {
                throw new InvalidOperationException( error );
            }
            return normalized;
        }

        private VideoSessionValue GetDescription( string sessionId, bool isOffer )
        {
            if( !_sessions.TryGetValue( sessionId, out SessionState state ) )
            {
                return VideoSessionValue.Empty();
            }

            lock( state.Gate )
            {
                state.LastTouchedUtc = DateTime.UtcNow;

                string sdp = isOffer ? state.OfferSdp : state.AnswerSdp;
                DateTime? updatedUtc = isOffer ? state.OfferUpdatedUtc : state.AnswerUpdatedUtc;
                if( string.IsNullOrWhiteSpace( sdp ) )
                {
                    return VideoSessionValue.Empty();
                }
                return VideoSessionValue.Value( sdp, updatedUtc );
            }
        }

        private static void ValidateSdp( string sdp, string descriptionName )
        {
            if( string.IsNullOrWhiteSpace( sdp ) )
            {
                throw new InvalidOperationException( $"{descriptionName} SDP가 비어 있습니다." );
            }
            if( sdp.Length > MaxSdpCharacterCount )
            {
                throw new InvalidOperationException( $"{descriptionName} SDP가 허용 크기를 초과했습니다." );
            }
        }

        private void CleanupExpiredSessionsIfNeeded()
        {
            int count = Interlocked.Increment( ref _operationCount );
            // 매 요청마다 전체 Dictionary를 순회하지 않는다.
            if( count % 32 != 0 )
            {
                return;
            }

            DateTime threshold = DateTime.UtcNow - SessionLifetime;
            foreach( var pair in _sessions )
            {
                DateTime lastTouchedUtc;
                lock( pair.Value.Gate )
                {
                    lastTouchedUtc = pair.Value.LastTouchedUtc;
                }
                if( lastTouchedUtc >= threshold )
                {
                    continue;
                }
                _sessions.TryRemove(pair.Key, out _ );
            }
        }

        private sealed class SessionState
        {
            public readonly object Gate = new object();

            public string OfferSdp;
            public string AnswerSdp;

            public DateTime? OfferUpdatedUtc;
            public DateTime? AnswerUpdatedUtc;

            public DateTime LastTouchedUtc = DateTime.UtcNow;
        }
    }
}
#endif
