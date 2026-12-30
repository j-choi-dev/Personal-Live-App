#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using StudioObsAgentSDK.Application;
using StudioObsAgentSDK.Infrastructure;
#endif
using Zenject;

namespace LiveAppCore.Installer
{
    /// <summary>
    /// OBS Agent SDK (Domain → Infrastructure, Application) 바인딩
    /// </summary>
    /// <remarks>
    /// Agent exe 와 본 앱 STANDALONE 이 함께 사용한다.
    /// Agent 가 사용하는 StudioSystemSDK / StudioNetworkSDK 의 Domain 은 각 씬의 Installer 가 바인딩한다.
    /// 씬에서 Missing Script 가 되지 않도록 클래스는 항상 존재하고, 바인딩만 데스크톱에서 수행한다.
    /// </remarks>
    public class StudioObsAgentSDKInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
            InfrastructureBinding();
            ContextBinding();
#endif
        }

#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
        /// <summary>
        /// Domain Interface → Infrastructure (IDisposable 구현체는 씬 종료 시 Dispose 됨)
        /// </summary>
        private void InfrastructureBinding()
        {
            Container
                .BindInterfacesTo<ObsAgentConfigInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<SecureTokenInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<ObsProcessController>()
                .AsSingle();
            Container
                .BindInterfacesTo<ObsWebSocketController>()
                .AsSingle();
            Container
                .BindInterfacesTo<YoutubeOAuthInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<YoutubeCredentialInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<YoutubeLiveApiInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<VideoSessionInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<ObsReceiverPageInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<AgentHttpServerInfrastructure>()
                .AsSingle();
        }

        /// <summary>
        /// Application (Context)
        /// </summary>
        /// <remarks>
        /// 각 Context 는 생성 시점에 HTTP 요청 구독을 시작하므로,
        /// 다른 곳에서 주입받지 않는 Context (VideoSignaling 등) 도 동작하도록 전부 NonLazy 로 생성한다.
        /// </remarks>
        private void ContextBinding()
        {
            Container
                .BindInterfacesTo<AgentConfigContext>()
                .AsSingle()
                .NonLazy();
            Container
                .BindInterfacesTo<AgentServerContext>()
                .AsSingle()
                .NonLazy();
            Container
                .BindInterfacesTo<ObsControlContext>()
                .AsSingle()
                .NonLazy();
            Container
                .BindInterfacesTo<YoutubeLiveContext>()
                .AsSingle()
                .NonLazy();
            Container
                .BindInterfacesTo<VideoSignalingContext>()
                .AsSingle()
                .NonLazy();
        }
#endif
    }
}
