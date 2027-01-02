#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using Cysharp.Threading.Tasks;
using StudioObsAgentSDK.Application;
using StudioObsAgentSDK.Domain;
using StudioRendererSDK.Domain;
using System;
using System.Threading;
using UniRx;

namespace LiveAppUI.Model
{
    /// <summary>
    /// OBS Agent exe 의 서버 / 연결 정보 / 메시지 Model
    /// </summary>
    /// <remarks>
    /// Context 의 통지는 Thread Pool 에서 올 수 있으므로 메인 스레드로 옮겨서 전달.
    /// </remarks>
    public class ObsAgentServerModel : IObsAgentServerModel
    {
        // Agent exe 는 iPhone 등 다른 기기에서 접속하므로 LAN 전체에서 수신
        private const AgentServerScope ServerScope = AgentServerScope.Lan;

        private IAgentConfigContext _agentConfigContext;
        private IAgentServerContext _agentServerContext;
        private IObsControlContext _obsControlContext;
        private IYoutubeLiveContext _youtubeLiveContext;
        private IVideoSignalingContext _videoSignalingContext;

        public IObservable<string> OnSystemMessageChanged => Observable
            .Merge(
                _agentConfigContext.OnSystemMessageChanged,
                _agentServerContext.OnSystemMessageChanged,
                _obsControlContext.OnSystemMessageChanged,
                _youtubeLiveContext.OnSystemMessageChanged,
                _youtubeLiveContext.OnStateChanged.Select(state => $"YouTube 상태: {state}"),
                _videoSignalingContext.OnSystemMessageChanged)
            .ObserveOnMainThread();

        public IObservable<bool> OnServerRunningChanged => _agentServerContext.OnRunningChanged
            .ObserveOnMainThread();

        public IObservable<string> OnAgentTokenChanged => _agentConfigContext.OnConfigChanged
            .Select(config => config.agentToken)
            .DistinctUntilChanged()
            .ObserveOnMainThread();

        public bool IsServerRunning => _agentServerContext.IsRunning;
        public bool IsObsRunning => _obsControlContext.IsObsRunning;
        public string Endpoint => _agentConfigContext.GetEndpoint();
        public string AgentToken => _agentConfigContext.Current.agentToken;
        public string YoutubeOAuthClientId => _agentConfigContext.Current.youtubeOAuthClientId ?? string.Empty;

        public ObsAgentServerModel(IAgentConfigContext agentConfigContext,
            IAgentServerContext agentServerContext,
            IObsControlContext obsControlContext,
            IYoutubeLiveContext youtubeLiveContext,
            IVideoSignalingContext videoSignalingContext)
        {
            _agentConfigContext = agentConfigContext;
            _agentServerContext = agentServerContext;
            _obsControlContext = obsControlContext;
            _youtubeLiveContext = youtubeLiveContext;
            _videoSignalingContext = videoSignalingContext;
        }

        public async UniTask<ObsAgentSettingResult> InitializeAsync()
        {
            // 1. 설정 초기화 (youtubeAuth.bin 포함)
            ObsCommandResult initializeResult = await _agentConfigContext.InitializeAsync();
            if (initializeResult.IsSuccess == false)
            {
                return ToResult(initializeResult);
            }

            // 2. 초기화된 설정으로 서버 시작
            return ToResult(_agentServerContext.StartOrRestart(ServerScope));
        }

        public ObsAgentSettingResult RestartServer()
            => ToResult(_agentServerContext.StartOrRestart(ServerScope));

        public async UniTask<ObsAgentSettingResult> TestObsConnectionAsync()
        {
            ObsCommandResult result = await _obsControlContext.RequestAsync(ObsRequestType.GetVersion, CancellationToken.None);
            return ToResult(result);
        }

        public string CreateConnectionInfoText()
            => _agentConfigContext.CreateConnectionInfoText();

        private static ObsAgentSettingResult ToResult(ObsCommandResult result)
        {
            if (result == null)
            {
                return ObsAgentSettingResult.Fail("처리 결과가 없습니다.");
            }
            return result.IsSuccess
                ? ObsAgentSettingResult.Ok(result.Message)
                : ObsAgentSettingResult.Fail(result.Message);
        }
    }
}
#endif
