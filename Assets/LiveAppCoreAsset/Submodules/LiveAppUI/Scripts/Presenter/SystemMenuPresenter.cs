using Cysharp.Threading.Tasks;
using LiveApp;
using LiveAppUI.View;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    public class SystemMenuPresenter : MonoBehaviour
    {
        [Header("Editor Only")]
        [Tooltip("Set PairingBTN UI : true = ClientView, false = HostView")]
        [SerializeField] private bool _useClientViewInEditor = false; 
        
        private ISystemMenuView _systemMenuView;
        private IPairingHostView _pairingHostView;
        private IPairingClientView _pairingClientView;
        private IARKitFacialTrackingModel _facialTrackingModel;
        private IARKitBodyTrackingModel _bodyTrackingModel;

        [Inject]
        public void Initialize( ISystemMenuView systemMenuView,
            IPairingHostView pairingHostView,
            IPairingClientView pairingClientView,
            IARKitFacialTrackingModel facialTrackingModel,
            IARKitBodyTrackingModel bodyTrackingModel)
        {
            _systemMenuView = systemMenuView;
            _pairingHostView = pairingHostView;
            _pairingClientView = pairingClientView;
            _facialTrackingModel = facialTrackingModel;
            _bodyTrackingModel = bodyTrackingModel;
        }

        private void Awake()
        {
            _systemMenuView.OnClickEmergency
                .Subscribe( _ => Debug.Log( "Emergency" ) )
                .AddTo( this );
            _systemMenuView.OnClickLock
                .Subscribe( _ => Debug.Log( $"Lock : {_}" ) )
                .AddTo( this );
            _systemMenuView.OnClickRec
                .Subscribe( _ => Debug.Log( $"Rec : {_}" ) )
                .AddTo( this);
            _systemMenuView.OnClickCalibration
                .Subscribe(_ =>
                {
                    _facialTrackingModel.ResetTracking();
                    _bodyTrackingModel.ResetTracking();
                    _bodyTrackingModel.SetAbleTracking(true);
                })
                .AddTo(this);

            //플랫폼 별 Pairing BTN 클릭 시 활성화할 UI 분기처리
            _systemMenuView.OnClickPairing
                .Subscribe(_ => 
                {
#if UNITY_EDITOR
                    if(_useClientViewInEditor)
                    {
                        _pairingClientView.Show();
                    }
                    else
                    {
                        _pairingHostView.Show();
                    }
#elif UNITY_IOS
                    _pairingClientView.Show();
#else
                    _pairingHostView.Show();
#endif
                })
                .AddTo(this);
        }
    }
}
