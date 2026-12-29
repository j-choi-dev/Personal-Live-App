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
                .Bind<IObsAgentContext>()
                .To<ObsAgentContext>()
                .AsSingle();
            Container
                .Bind<IObsAgentSettingContext>()
                .To<ObsAgentSettingContext>()
                .AsSingle();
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

#if LIVEAPP_STANDALONE
            // IObsAgentControlDomain + IObsAgentSettingDomain + IDisposable 을 같은 인스턴스로 바인딩
            Container
                .BindInterfacesTo<ObsAgentProcessController>()
                .AsSingle()
                .NonLazy();
#else
            // 별도 OBS Agent 앱에 HTTP로 접속
            Container
                .Bind<IObsAgentControlDomain>()
                .To<ObsAgentController>()
                .AsSingle()
                .NonLazy();
            Container
                .Bind<IObsAgentSettingDomain>()
                .To<InvalidObsAgentSettingController>()
                .AsSingle();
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