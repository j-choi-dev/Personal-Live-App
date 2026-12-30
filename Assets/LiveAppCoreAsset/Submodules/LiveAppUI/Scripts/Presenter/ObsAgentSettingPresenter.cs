using Cysharp.Threading.Tasks;
using LiveAppUI.Model;
using StudioRendererSDK.Domain;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    public class ObsAgentSettingPresenter : MonoBehaviour
    {
        private IObsAgentSettingView _settingView;
        private IObsAgentSettingModel _settingModel;
        private IOBSConfigView _obsConfigView;

        private bool _isProcessing;

        [Inject]
        public void Initialize(IObsAgentSettingView settingView,
            IObsAgentSettingModel settingModel,
            [InjectOptional] IOBSConfigView obsConfigView)
        {
            _settingView = settingView;
            _settingModel = settingModel;
            _obsConfigView = obsConfigView;
        }

        private void Awake()
        {
            // 같은 프로세스 안의 Agent 를 사용할 때는 Endpoint / Token 이 자동으로 채워지므로 입력 UI를 비표시.
            // (Agent exe 에는 ObsConfigView 가 없으므로 선택 주입)
            _obsConfigView?.SetRemoteAgentFieldsVisible(_settingModel.IsAvailable == false);

            // non-STANDALONE (별도 OBS Agent 앱 사용) 에서는 탭 자체를 블록
            if (_settingModel.IsAvailable == false)
            {
                _settingView.SetAvailable(false);
                return;
            }

            _settingView.SetAvailable(true);
            SubscribeView();
            SubscribeModel();
        }

        private void SubscribeView()
        {
            _settingView.OnClickApply
                .Subscribe(_ => Apply())
                .AddTo(this);
            _settingView.OnClickRegenerateToken
                .Subscribe(_ => RegenerateToken())
                .AddTo(this);
            _settingView.OnClickLaunchObs
                .Subscribe(_ => LaunchObsAsync().Forget())
                .AddTo(this);
        }

        private void SubscribeModel()
        {
            _settingModel.OnSettingChanged
                .Subscribe(setting => _settingView.SetSettingWithoutNotify(
                    setting.obsExecutablePath,
                    setting.obsWebSocketPassword,
                    setting.obsSceneName,
                    setting.obsSourceName))
                .AddTo(this);
        }

        private void Apply()
        {
            if (_isProcessing)
            {
                return;
            }

            var data = new ObsAgentSettingData
            {
                obsExecutablePath = _settingView.ObsExecutablePath,
                obsWebSocketPassword = _settingView.ObsWebSocketPassword,
                obsSceneName = _settingView.ObsSceneName,
                obsSourceName = _settingView.ObsSourceName
            };
            ShowResult(_settingModel.ApplySetting(data));
        }

        private void RegenerateToken()
        {
            if (_isProcessing)
            {
                return;
            }
            ShowResult(_settingModel.RegenerateAgentToken());
        }

        private async UniTaskVoid LaunchObsAsync()
        {
            if (_isProcessing)
            {
                return;
            }

            _isProcessing = true;
            _settingView.SetInteractable(false);
            _settingView.SetStatusText("OBS 실행 중...");
            try
            {
                ShowResult(await _settingModel.LaunchObsProcess());
            }
            finally
            {
                _isProcessing = false;
                // 실행 대기 중에 Scene 이 종료된 경우 대비
                if (this != null)
                {
                    _settingView.SetInteractable(true);
                }
            }
        }

        private void ShowResult(ObsAgentSettingResult result)
        {
            if (result == null)
            {
                return;
            }
            _settingView.SetStatusText(result.message);
        }
    }
}
