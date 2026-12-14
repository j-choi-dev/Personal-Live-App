using System;
using System.Collections.Generic;
using System.Text;
using LiveApp;
using LiveAppUI.Model;
using LiveAppUI.View;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    public class PairingHostPresenter : MonoBehaviour
    {
        private IPairingHostView _view;
        private IPairingHostModel _model;
        private QRTextureGenerator _qrGenerator;

        [Inject]
        public void Initialize(IPairingHostView view, IPairingHostModel model)
        {
            _view = view;
            _model = model;
        }

        private void Awake()
        {
            _qrGenerator = new QRTextureGenerator();
            _view.Hide();

            SubscribeView();
            SubscribeModel();
        }

        private void SubscribeView()
        {
            _view.OnClickStart
                .Subscribe(_ => _model.TryStartHosting())
                .AddTo(this);

            _view.OnClickStop
                .Subscribe(_ => _model.StopHosting())
                .AddTo(this);

            _view.OnClickDisconnect
                .Subscribe(_ => _model.Disconnect())
                .AddTo(this);

            _view.OnClickRegenerate
                .Subscribe(_ => _model.RegenerateCode())
                .AddTo(this);

            _view.OnClickClose
                .Subscribe(_ => _view.Hide())
                .AddTo(this);
        }

        private void SubscribeModel()
        {
            _model.Status
                .Subscribe(status => _view.SetState(status))
                .AddTo(this);

            _model.QRText
                .Subscribe(qrtext => ShowQR(qrtext))
                .AddTo(this);

            _model.IsQRBlurred
                .Subscribe(flag => _view.SetQRCover(flag))
                .AddTo(this);

            _model.AddressText
                .Subscribe(address => _view.SetAddressText(address))
                .AddTo(this);

            _model.CodeText
                .Subscribe(code => _view.SetCode(code))
                .AddTo(this);

            _model.DeviceNameText
                .Subscribe(device => _view.SetDeviceName(device))
                .AddTo(this);

        }

        private void ShowQR(string qrText)
        {
            Texture qrImage = qrText == null ? null : _qrGenerator.Draw(qrText);
            _view.SetQRImage(qrImage);
        }

        private void OnDestroy()
        {
            _qrGenerator?.Dispose();
        }
    }
}
