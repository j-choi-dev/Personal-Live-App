#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System;

namespace StudioObsAgentSDK.Domain
{
    /// <summary>
    /// Agent HTTP 서버 (수신 / 파싱 / 인증 / 경로 판별 / 응답 전송)를 담당하는 Interface
    /// </summary>
    /// <remarks>
    /// 수신한 요청은 판별한 경로(AgentApiRoute)와 함께 OnRequestReceived 로 통지만 하고, 응답 내용은 구독한 Context 가 RespondJson / RespondText 로 전달.
    /// 인증 실패, 미등록 경로, Method 불일치도 각각 Unauthorized / NotFound / MethodNotAllowed 로 통지.
    /// (OnRequestReceived 는 Thread Pool 에서 발생)
    /// </remarks>
    public interface IAgentHttpServerDomain
    {
        /// <summary>
        /// 서버 실행 여부
        /// </summary>
        bool IsRunning { get; }

        /// <summary>
        /// 요청 수신 통지
        /// </summary>
        IObservable<AgentHttpRequestValue> OnRequestReceived { get; }

        /// <summary>
        /// 서버 시작
        /// </summary>
        /// <param name="value">Port, 수신 범위, 인증 Token</param>
        /// <returns>시작 성공 여부</returns>
        bool Start( AgentServerValue value );

        /// <summary>
        /// 서버 정지
        /// </summary>
        void Stop();

        /// <summary>
        /// 인증에 사용하는 Agent Token 변경 (실행 중에도 즉시 반영)
        /// </summary>
        void UpdateAccessToken( string accessToken );

        /// <summary>
        /// JSON 응답 전송
        /// </summary>
        /// <param name="requestId">AgentHttpRequestValue.RequestId</param>
        /// <param name="statusCode">HTTP 상태 코드</param>
        /// <param name="body">JSON 으로 변환할 응답 데이터 ([Serializable] 클래스)</param>
        void RespondJson<T>( string requestId, int statusCode, T body );

        /// <summary>
        /// 텍스트 응답 전송
        /// </summary>
        /// <param name="requestId">AgentHttpRequestValue.RequestId</param>
        /// <param name="statusCode">HTTP 상태 코드</param>
        /// <param name="contentType">Content-Type (예: text/html; charset=utf-8)</param>
        /// <param name="text">본문</param>
        void RespondText( string requestId, int statusCode, string contentType, string text );
    }
}
#endif
