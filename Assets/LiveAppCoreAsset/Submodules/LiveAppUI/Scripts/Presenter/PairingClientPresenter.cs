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

            //_view.OnClickQRScan //나중에 QRScan 작업 후 예정 @OH 26.12.07

            _view.OnClickClose
                .Subscribe(_ => _view.Hide()) //연결은 유지하고 UI만 닫음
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
        }
    }
}
