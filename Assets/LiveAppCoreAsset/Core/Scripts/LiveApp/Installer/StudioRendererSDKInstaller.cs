using StudioRendererSDK.Application;
using StudioRendererSDK.Domain;
using StudioRendererSDK.Infrastructure;
using UnityEngine;
using Zenject;

namespace LiveAppCore.Installer
{
    public class StudioRendererSDKInstaller : MonoInstaller
    {
        [SerializeField] private ObsRenderTextureVideoSource _obsRenderSource = null;
        [SerializeField] private ObsWebRtcSenderSession _obsRenderSendSession = null;

        public override void InstallBindings()
        {
            Container
                .Bind<IRenderSendContext>()
                .To<RenderSendContext>()
                .AsSingle();
            Container
                .Bind<IWebRtcSenderSessionDomain>()
                .FromInstance(_obsRenderSendSession)
                .AsSingle();
            Container
                .Bind<IObsVideoSource>()
                .FromInstance(_obsRenderSource)
                .AsSingle();

            // YouTube Stream Key 저장 (STANDALONE / HTTP 공통)
            Container
                .Bind<IYoutubeStreamKeyDomain>()
                .To<YoutubeStreamKeyInfrastructure>()
                .AsSingle();
            Container
                .BindInterfacesTo<YoutubeStreamKeyContext>()
                .AsSingle();

#if !LIVEAPP_STANDALONE
            // 별도 OBS Agent 앱에 HTTP로 접속
            // (STANDALONE 은 같은 프로세스 안의 OBS Agent 를 사용하므로 바인딩하지 않음. OBS 제어는 LocalObsAgentModel → StudioObsAgentSDK 의 Context) @Choi
            Container
                .Bind<IObsAgentContext>()
                .To<ObsAgentContext>()
                .AsSingle();
            Container
                .Bind<IObsAgentControlDomain>()
                .To<ObsAgentController>()
                .AsSingle()
                .NonLazy();
#endif
            //Container
            //    .Bind( typeof(IObsVideoSource),
            //        typeof( IWebRtcSenderSessionDomain)
            //    )
            //    .FromInstance( _obsRenderSource )
            //    .AsSingle();
        }
    }
}