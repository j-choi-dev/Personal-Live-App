using LiveAppUI.Model;
using LiveAppUI.View;
using System;
using System.Collections.Generic;
using System.Text;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    public class PairingClientPresenter : MonoBehaviour
    {
        private IPairingClientView _view;
        private IPairingClientModel _model;

        [Inject]
        public void Initialize(IPairingClientView view, IPairingClientModel model)
        {
            _view = view;
            _model = model;
        }

        private void Awake()
        {
            _view.Hide();
            _view.HideScanner();
            _view.SetAddressInputText(_model.LastHostAddress); //마지막으로 연결된 pc 주소 미리 채우기

            SubscribeView();
            SubscribeModel();
        }

        private void SubscribeView()
        {
            _view.OnClickConnect //클릭 시점의 입력값을 읽어서 넘김
                .Subscribe(_ => _model.Connect(_view.AddressInputText, _view.CodeInputText))
                .AddTo(this);

            _view.OnClickDisconnect
                .Subscribe(_ => _model.Disconnect())
                .AddTo(this);

            _view.OnClickQRScan
                .Subscribe(_ => _model.StartScan())
                .AddTo(this);

            _view.OnClickCancelScan
                .Subscribe(_ => _model.CancelScan())
                .AddTo(this);

            _view.OnClickClose
                .Subscribe(_ => 
                {
                    _model.CancelScan(); //스캔 중이었다면 카메라 닫고 얼굴 추적 세션 재개
                    _view.Hide();   //연결은 유지하고 UI만 닫음
                }) 
                .AddTo(this);
        }

        private void SubscribeModel()
        {
            _model.Status
                .Subscribe(status => _view.SetState(status))
                .AddTo(this);

            _model.AddressText
                .Where(address => string.IsNullOrEmpty(address) == false) //빈 값으로 사용자 입력을 지우지 않도록
                .Subscribe(address => _view.SetAddressInputText(address))
                .AddTo(this);

            _model.MessageText
                .Subscribe(m => _view.SetMessageText(m))
                .AddTo(this);

            _model.KeepScreenAwake
                .Subscribe(flag => _view.SetScreenAwake(flag))
                .AddTo(this);

            _model.IsScanning
                .Subscribe(isScanning =>
                {
                    if (isScanning)
                    {
                        _view.ShowScanner(_model.ScanCameraTex);
                    }
                    else
                    {
                        _view.HideScanner();
                    }
                })
                .AddTo(this);

            //카메라의 실제 해상도와 회전값은 첫 프레임이 온 뒤에 알 수 있어서 스캔 중에는 매프레임 값 매칭
            Observable.EveryUpdate()
                .Where(_ => _model.IsScanning.Value)
                .Subscribe(_ => _view.SetScannerOrientation(_model.ScanCameraRotationAngle, _model.IsScanCameraUpsideDown))
                .AddTo(this);

            _model.OnScannedInput
                .Subscribe(input =>
                {
                    _view.SetAddressInputText(input.Address);
                    _view.SetCodeInputText(input.Code);
                })
                .AddTo(this);
        }
    }
}
