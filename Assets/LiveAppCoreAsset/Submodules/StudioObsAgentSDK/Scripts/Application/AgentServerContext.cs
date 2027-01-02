#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioObsAgentSDK.Application
{
    /// <summary>
    /// Agent HTTP 서버 제어 관련 Application층 구현 클래스
    /// </summary>
    public sealed class AgentServerContext : IAgentServerContext, IDisposable
    {
        private const int MinAgentPort = 1024;
        private const int MaxAgentPort = 65535;

        private readonly IObsAgentConfigDomain _obsAgentConfigDomain;
        private readonly IAgentHttpServerDomain _agentHttpServerDomain;
        private readonly IVideoSessionDomain _videoSessionDomain;
        private readonly IObsProcessDomain _obsProcessDomain;

        private readonly object _serverLock = new object();
        private readonly object _notifyLock = new object();
        private readonly IDisposable _requestSubscription;

        private readonly Subject<string> _onSystemMessageChanged = new Subject<string>();
        public IObservable<string> OnSystemMessageChanged => _onSystemMessageChanged;

        private readonly Subject<bool> _onRunningChanged = new Subject<bool>();
        public IObservable<bool> OnRunningChanged => _onRunningChanged;

        public bool IsRunning => _agentHttpServerDomain.IsRunning;

        public AgentServerContext(
            IObsAgentConfigDomain obsAgentConfigDomain,
            IAgentHttpServerDomain agentHttpServerDomain,
            IVideoSessionDomain videoSessionDomain,
            IObsProcessDomain obsProcessDomain)
        {
            _obsAgentConfigDomain = obsAgentConfigDomain;
            _agentHttpServerDomain = agentHttpServerDomain;
            _videoSessionDomain = videoSessionDomain;
            _obsProcessDomain = obsProcessDomain;

            _requestSubscription = _agentHttpServerDomain.OnRequestReceived.Subscribe(OnRequestReceived);
        }

        public ObsCommandResult StartOrRestart(AgentServerScope scope)
        {
            ObsAgentConfiguration config = _obsAgentConfigDomain.Current;

            // 서버에 넘기기 전에 설정값 검증
            if (config.listenPort < MinAgentPort || config.listenPort > MaxAgentPort)
            {
                return Fail($"Agent 포트는 {MinAgentPort}~{MaxAgentPort} 범위로 설정하세요.");
            }
            if (string.IsNullOrWhiteSpace(config.agentToken) || config.agentToken.Length < ObsAgentConstValue.AgentTokenLength)
            {
                return Fail($"Agent Token은 {ObsAgentConstValue.AgentTokenLength}자 이상이어야 합니다.");
            }

            bool isLoopbackOnly = scope == AgentServerScope.LocalOnly || config.allowLanClients == false;
            bool isStarted;
            lock (_serverLock)
            {
                // 1. 실행 중이면 정지 → 2. 이전 WebRTC 세션 정리
                if (_agentHttpServerDomain.IsRunning)
                {
                    _agentHttpServerDomain.Stop();
                }
                _videoSessionDomain.Clear();

                // 3. 현재 설정으로 서버 값 구성 → 4. 시작
                var value = new AgentServerValue
                {
                    Port = config.listenPort,
                    BindLoopbackOnly = isLoopbackOnly,
                    AccessToken = config.agentToken
                };
                isStarted = _agentHttpServerDomain.Start(value);
            }

            PublishRunning(isStarted);
            if (isStarted == false)
            {
                return Fail($"Agent 서버를 시작하지 못했습니다. Port={config.listenPort} 를 다른 프로그램이 사용 중인지 확인하세요.");
            }

            string scopeText = isLoopbackOnly ? "같은 PC에서만 접속 가능" : "LAN 접속 가능";
            string message = $"Agent 서버를 시작했습니다. Port={config.listenPort} ({scopeText})";
            PublishMessage(message);
            return ObsCommandResult.Ok(message);
        }

        public void Stop()
        {
            bool wasRunning;
            lock (_serverLock)
            {
                wasRunning = _agentHttpServerDomain.IsRunning;
                if (wasRunning)
                {
                    _agentHttpServerDomain.Stop();
                }
                _videoSessionDomain.Clear();
            }

            if (wasRunning)
            {
                PublishMessage("Agent 서버를 중지했습니다.");
            }
            PublishRunning(false);
        }

        public void Dispose()
        {
            _requestSubscription?.Dispose();
            _onSystemMessageChanged.OnCompleted();
            _onSystemMessageChanged.Dispose();
            _onRunningChanged.OnCompleted();
            _onRunningChanged.Dispose();
        }

        /// <summary>
        /// 서버가 판별한 공통 오류 응답
        /// </summary>
        /// <remarks>
        /// 서버는 통지를 직렬화하므로 여기서 오래 걸리는 처리를 하면 다른 요청이 모두 대기한다.
        /// 또한 예외가 밖으로 나가면 구독이 끊기므로 모든 예외를 여기서 처리한다.
        /// </remarks>
        private void OnRequestReceived(AgentHttpRequestValue request)
        {
            try
            {
                switch (request.Route)
                {
                    case AgentApiRoute.Unauthorized:
                        RespondError(request.RequestId, 401, "Authorization Bearer Token이 올바르지 않습니다.");
                        break;
                    case AgentApiRoute.NotFound:
                        RespondError(request.RequestId, 404, "API 경로를 찾을 수 없습니다.");
                        break;
                    case AgentApiRoute.MethodNotAllowed:
                        RespondError(request.RequestId, 405, "해당 API에서 지원하지 않는 HTTP Method입니다.");
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void RespondError(string requestId, int statusCode, string message)
        {
            _agentHttpServerDomain.RespondJson(requestId, statusCode, AgentApiResponse.Error(message, _obsProcessDomain.IsRunning()));
        }

        private ObsCommandResult Fail(string message)
        {
            PublishMessage($"Agent 서버 시작 실패: {message}");
            return ObsCommandResult.Fail(message);
        }

        private void PublishRunning(bool isRunning)
        {
            lock (_notifyLock)
            {
                _onRunningChanged.OnNext(isRunning);
            }
        }

        private void PublishMessage(string message)
        {
            lock (_notifyLock)
            {
                _onSystemMessageChanged.OnNext(message);
            }
        }
    }
}
#endif
