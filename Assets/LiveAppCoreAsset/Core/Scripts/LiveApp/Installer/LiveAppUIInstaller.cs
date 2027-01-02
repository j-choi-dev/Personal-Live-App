using LiveApp;
using LiveApp.UI;
using LiveApp.UI.Presenter;
using LiveAppUI.Model;
using LiveAppUI.Presenter;
using LiveAppUI.View;
using System;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Installer
{
    public class LiveAppUIInstaller : MonoInstaller
    {
        [SerializeField] private NoticeModalView _noticeModalView;
        [SerializeField] private MainMenuView _mainMenuView;
        [SerializeField] private ResourceMenuView _resourceMenuView;
        [SerializeField] private ServerModalView _serverModalView;
        [SerializeField] private RoomModalView _roomModalView;
        [SerializeField] private ResourceListView _resourceListView;
#if (UNITY_EDITOR && UNITY_STANDALONE) || LIVEAPP_STANDALONE
        [SerializeField] private ResourceInspectorView _resourceInspectorView;
#else
        [SerializeField] private ResourceRemoveView _resourceRemoveView;
        [SerializeField] private TransformInspectorView _transformInspectorView;
#endif
        [SerializeField] private ConfigMenuView _configMenuView;
        [SerializeField] private ObsConfigView _obsConfigView;
        [SerializeField] private YoutubeConfigView _youtubeConfigView;
        // TODO ConfigMenuView_PC 의 Agent 탭 (모바일 Scene 에서는 사용X) @Choi
        [SerializeField] private ObsAgentSettingView _obsAgentSettingView;
        [SerializeField] private ResourceGimmickView _gimmickControlView;
        [SerializeField] private SystemMenuView _systemMenuView;
        [SerializeField] private PickableAreaView _playAreaView;
        [SerializeField] private PairingHostView _pairingHostView;
        [SerializeField] private PairingClientView _pairingClientView;

        public override void InstallBindings()
        {
            ViewBinding();
            ModelBinding();
        }

        private void ViewBinding()
        {
            Container
                .Bind<IMainMenuView>()
                .FromInstance(_mainMenuView);
            Container
                .Bind<IResourceMenuView>()
                .FromInstance(_resourceMenuView);
            Container
                .Bind<IServerModalView>()
                .FromInstance(_serverModalView);
            Container
                .Bind<IRoomModalView>()
                .FromInstance(_roomModalView);
            Container
                .Bind<IResourceListView>()
                .FromInstance(_resourceListView);
#if (UNITY_EDITOR && UNITY_STANDALONE) || LIVEAPP_STANDALONE
            Container
                .Bind(typeof(ITransformInspectorView),
                      typeof(IResourceRemoveView))
                .FromInstance(_resourceInspectorView);
#else
            Container
                .Bind<IResourceRemoveView>()
                .FromInstance(_resourceRemoveView);
            Container
                .Bind<ITransformInspectorView>()
                .FromInstance(_transformInspectorView);
#endif
            Container
                .Bind<IConfigMenuView>()
                .FromInstance(_configMenuView);
            Container
                .Bind<IOBSConfigView>()
                .FromInstance(_obsConfigView);
            Container
                .Bind<IYoutubeConfigView>()
                .FromInstance(_youtubeConfigView);
            if (_obsAgentSettingView != null)
            {
                Container
                    .Bind<IObsAgentSettingView>()
                    .FromInstance(_obsAgentSettingView);
            }
            Container
                .Bind<IResourceGimmickView>()
                .FromInstance(_gimmickControlView);
            Container
                .Bind<INoticeModalView>()
                .FromInstance(_noticeModalView);
            Container
                .Bind<ISystemMenuView>()
                .FromInstance(_systemMenuView);
            Container
                .Bind<IPickableAreaView>()
                .FromInstance(_playAreaView);
            Container
                .Bind<IPairingHostView>()
                .FromInstance(_pairingHostView);
            Container
                .Bind<IPairingClientView>()
                .FromInstance(_pairingClientView);
        }

        private void ModelBinding()
        {
            Container
                .Bind<ILogInModel>()
                .To<LogInModel>()
                .AsSingle();

            Container
                .Bind<IOAuthTokenModel>()
                .To<OAuthTokenModel>()
                .AsSingle();

            Container
                .Bind<IResourceListModel>()
                .To<ResourceListModel>()
                .AsSingle();

#if LIVEAPP_STANDALONE
            // 같은 프로세스 안의 OBS Agent 를 사용.(StudioObsAgentSDKInstaller 필요) -> 시작 시 Agent 서버를 실행해야 하므로 NonLazy. @Choi
            Container
                .Bind( typeof( IObsAgentModel ),
                       typeof( IDisposable ) )
                .To<LocalObsAgentModel>()
                .AsSingle()
                .NonLazy();
            Container
                .Bind<IObsAgentSettingModel>()
                .To<ObsAgentSettingModel>()
                .AsSingle();
#else
            // 별도 OBS Agent 앱에 HTTP로 접속
            Container
                .Bind<IObsAgentModel>()
                .To<ObsAgentModel>()
                .AsSingle();
            Container
                .Bind<IObsAgentSettingModel>()
                .To<InvalidObsAgentSettingModel>()
                .AsSingle();
#endif

            Container
                .Bind<IARKitFacialTrackingModel>()
                .To<ARKitFacialTrackingModel>()
                .AsSingle()
                .NonLazy();

            Container
                .Bind<IARKitBodyTrackingModel>()
                .To<ARKitBodyTrackingModel>()
                .AsSingle()
                .NonLazy();

            Container
                .Bind<ILipSyncModel>()
                .To<LipSyncModel>()
                .AsSingle()
                .NonLazy();

            Container
                .Bind<IResourceGimmickModel>()
                .To<ResourceGimmickModel>()
                .AsSingle();

            Container
                .Bind<IResourcePickModel>()
                .To<ResourcePickModel>()
                .AsSingle();

            Container
                .Bind<ITransformInspectorModel>()
                .To<TransformInspectorModel>()
                .AsSingle();

            Container
                .Bind<IPairingHostModel>()
                .To<PairingHostModel>()
                .AsSingle();

            Container
                .Bind<IPairingClientModel>()
                .To<PairingClientModel>()
                .AsSingle();

        }
    }
}
