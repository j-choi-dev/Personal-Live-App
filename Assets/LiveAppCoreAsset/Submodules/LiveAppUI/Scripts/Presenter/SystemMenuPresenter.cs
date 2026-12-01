using Cysharp.Threading.Tasks;
using LiveApp;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    public class SystemMenuPresenter : MonoBehaviour
    {
        private ISystemMenuView _systemMenuView;
        private IPairingHostView _pairingHostView;
        private IARKitFacialTrackingModel _facialTrackingModel;
        private IARKitBodyTrackingModel _bodyTrackingModel;

        [Inject]
        public void Initialize( ISystemMenuView systemMenuView,
            IPairingHostView pairingHostView,
            IARKitFacialTrackingModel facialTrackingModel,
            IARKitBodyTrackingModel bodyTrackingModel)
        {
            _systemMenuView = systemMenuView;
            _pairingHostView = pairingHostView;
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
            _systemMenuView.OnClickPairing
                .Subscribe(_ => _pairingHostView.Show())
                .AddTo(this);
        }
    }
}
