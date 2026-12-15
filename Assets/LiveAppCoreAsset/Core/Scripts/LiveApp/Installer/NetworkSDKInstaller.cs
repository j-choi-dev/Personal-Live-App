using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using StudioNetworkSDK.Infrastructure;
using Zenject;
using UnityEngine;
using System;

namespace LiveAppCore.Installer
{
    public class NetworkSDKInstaller : MonoInstaller
    {
        //FaceLink PC Host용 씬 오브젝트
        //LiveAppCore Scene의 FaceLink 오브젝트에 부착
        [Header("FaceLink")]
        [SerializeField] private TcpFaceLinkHost _faceLinkHost = null;
        [SerializeField] private UdpFaceFrameSource _faceFrameSource = null;

        public override void InstallBindings()
        {
            Container
                .Bind<INetworkSendContext>()
                .To<NetworkSendContext>()
                .AsSingle();

            Container
                .Bind<ISenderDomain>()
                .To<MqTTSender>()
                .AsSingle();

            Container
                .Bind<IReceiverDomain>()
                .To<MqTTReceiver>()
                .AsSingle();

            Container
                .Bind<IMqTTServerConfigDomain>()
                .To<ServerConfigData>()
                .AsSingle();

            //현재 inspector에서 지정하는 방식인데 추후 변경 가능성 있음 @OH 26.11.27
            Container
                .Bind(typeof(IFaceLinkHostReceiverDomain),
                      typeof(IFaceLinkHostSenderDomain))
                .FromInstance(_faceLinkHost);

            // 같은 UdpFaceFrameSource가 Tracking Installer에서는 IFaceFrameSourceDomain으로도 바인딩됨
            Container
                .Bind<IFaceFrameReceiverDomain>()
                .FromInstance(_faceFrameSource);

            Container
                .Bind<ILocalNetworkAddressDomain>()
                .To<LocalNetworkAddressProvider>()
                .AsSingle();

            Container
                .Bind(typeof(IFaceLinkHostContext),
                      typeof(IDisposable))
                .To<FaceLinkHostContext>()
                .AsSingle();

            Container
                .Bind(typeof(IFaceLinkClientReceiverDomain),
                      typeof(IFaceLinkClientSenderDomain),
                      typeof(IDisposable))
                .To<TcpFaceLinkClient>()
                .AsSingle();

            Container
                .Bind(typeof(IFaceFrameSenderDomain),
                      typeof(IDisposable))
                .To<UdpFaceFrameSender>()
                .AsSingle();

            Container
                .Bind<IFaceLinkDeviceInfoDomain>()
                .To<FaceLinkDeviceInfo>()
                .AsSingle();

            Container
                .Bind(typeof(IFaceLinkClientContext),
                      typeof(IDisposable))
                .To<FaceLinkClientContext>()
                .AsSingle();

            Container
                .Bind(typeof(IFaceLinkQRScanContext),
                      typeof(IDisposable))
                .To<FaceLinkQRScanContext>()
                .AsSingle();
        }

    }
}
