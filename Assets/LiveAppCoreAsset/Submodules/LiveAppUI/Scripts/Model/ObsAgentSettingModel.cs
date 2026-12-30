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
    /// OBS Agent 설정 Model (Agent exe / 본 앱 STANDALONE 공용)
    /// </summary>
    /// <remarks>
    /// 설정은 IAgentConfigContext, OBS 실행은 IObsControlContext 에 분배한다.
    /// Context 의 통지는 Thread Pool 에서 올 수 있으므로 메인 스레드로 옮겨서 전달.
    /// </remarks>
    public class ObsAgentSettingModel : IObsAgentSettingModel
    {
        private IAgentConfigContext _agentConfigContext;
        private IObsControlContext _obsControlContext;

        public bool IsAvailable => true;

        public IObservable<ObsAgentSettingData> OnSettingChanged => _agentConfigContext.OnConfigChanged
            .Select( ToSettingData )
            .ObserveOnMainThread();

        public ObsAgentSettingModel( IAgentConfigContext agentConfigContext,
            IObsControlContext obsControlContext )
        {
            _agentConfigContext = agentConfigContext;
            _obsControlContext = obsControlContext;
        }

        public ObsAgentSettingResult ApplySetting( ObsAgentSettingData data )
        {
            if( data == null )
            {
                return ObsAgentSettingResult.Fail( "설정값이 비어 있습니다." );
            }

            var setting = new ObsAgentSettingValue
            {
                obsExecutablePath = data.obsExecutablePath,
                obsWebSocketPassword = data.obsWebSocketPassword,
                // Token 은 화면에서 입력받지 않으므로 현재 값을 유지 (변경은 재생성으로만)
                agentToken = _agentConfigContext.Current.agentToken,
                obsSceneName = data.obsSceneName,
                obsSourceName = data.obsSourceName
            };
            return ToResult( _agentConfigContext.ApplySetting( setting ) );
        }

        public ObsAgentSettingResult RegenerateAgentToken()
            => ToResult( _agentConfigContext.RegenerateToken() );

        public async UniTask<ObsAgentSettingResult> LaunchObsProcess()
        {
            ObsCommandResult result = await _obsControlContext.LaunchObsAsync( CancellationToken.None );
            return ToResult( result );
        }

        private static ObsAgentSettingData ToSettingData( ObsAgentConfiguration config )
        {
            return new ObsAgentSettingData
            {
                obsExecutablePath = config.obsExecutablePath,
                obsWebSocketPassword = config.obsWebSocketPassword,
                obsSceneName = config.youtubeObsSceneName,
                obsSourceName = config.youtubeObsSourceName
            };
        }

        private static ObsAgentSettingResult ToResult( ObsCommandResult result )
        {
            if( result == null )
            {
                return ObsAgentSettingResult.Fail( "처리 결과가 없습니다." );
            }
            return result.IsSuccess
                ? ObsAgentSettingResult.Ok( result.Message )
                : ObsAgentSettingResult.Fail( result.Message );
        }
    }
}
#endif
