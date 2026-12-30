#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using LiveAppUI.Model;
using LiveAppUI.Presenter;
using StudioNetworkSDK.Domain;
using StudioNetworkSDK.Infrastructure;
using StudioSystemSDK.Domain;
#endif
using LiveAppUI.View;
using StudioSystemSDK.Infrastructure;
using UnityEngine;
using Zenject;

namespace LiveAppCore.Installer
{
    /// <summary>
    /// OBS Agent exe (OBSAgent.unity) 전용 바인딩
    /// </summary>
    /// <remarks>
    /// StudioSystemInstaller 는 Agent 에 필요 없는 바인딩 (카메라 QR, iOS 로그인 등) 을 포함하므로 사용하지 않고,
    /// Agent 가 사용하는 System / Network Domain 만 이 Installer 에서 바인딩한다.
    /// StudioObsAgentSDKInstaller 와 같은 SceneContext 에 등록해서 사용.
    /// </remarks>
    public class ObsAgentAppInstaller : MonoInstaller
    {
        [SerializeField] private CryptoKeySetting _cryptoKeySetting = null;
        [SerializeField] private ObsAgentSettingView _obsAgentSettingView = null;
        [SerializeField] private ObsAgentServerView _obsAgentServerView = null;

        public override void InstallBindings()
        {
#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
            SystemBinding();
            ViewBinding();
            ModelBinding();
#endif
        }

#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
        /// <summary>
        /// Agent Context 가 사용하는 StudioSystemSDK / StudioNetworkSDK Domain
        /// </summary>
        private void SystemBinding()
        {
            Container
                .Bind<IFileSystemDomain>()
                .To<FileSystemInfrastructure>()
                .AsSingle();
            Container
                .Bind<IFileSerializeDomain>()
                .To<FileSerializer>()
                .AsSingle();
            Container
                .Bind<ICryptoProcessDomain>()
                .To<AESCryptoProcessor>()
                .AsSingle();
            Container
                .Bind<ICryptoKeySettingDomain>()
                .FromInstance( _cryptoKeySetting )
                .AsSingle();
            Container
                .Bind<ILocalNetworkAddressDomain>()
                .To<LocalNetworkAddressProvider>()
                .AsSingle();
        }

        private void ViewBinding()
        {
            Container
                .Bind<IObsAgentSettingView>()
                .FromInstance( _obsAgentSettingView );
            Container
                .Bind<IObsAgentServerView>()
                .FromInstance( _obsAgentServerView );
        }

        private void ModelBinding()
        {
            Container
                .Bind<IObsAgentSettingModel>()
                .To<ObsAgentSettingModel>()
                .AsSingle();
            Container
                .Bind<IObsAgentServerModel>()
                .To<ObsAgentServerModel>()
                .AsSingle();
        }
#endif
    }
}
