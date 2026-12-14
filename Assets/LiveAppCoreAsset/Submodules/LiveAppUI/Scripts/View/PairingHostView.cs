using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using System.Text;
using UniRx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiveAppUI.Model;

namespace LiveAppUI.View
{
    public class PairingHostView : MonoBehaviour, IPairingHostView
    {
        [SerializeField] private GameObject _root = null;
        [SerializeField] private ObservableButton _startButton = null;
        [SerializeField] private ObservableButton _stopButton = null;
        [SerializeField] private ObservableButton _disconnectButton = null;
        [SerializeField] private ObservableButton _regenerateButton = null;
        [SerializeField] private ObservableButton _closeButton = null;
        [SerializeField] private TMP_Text _address = null;
        [SerializeField] private TMP_Text _code = null;
        [SerializeField] private TMP_Text _connectionState = null;
        [SerializeField] private TMP_Text _deviceName = null;

        [SerializeField] private RawImage _qrImage = null;
        /// <summary>QR 도용 방지를 위한 연결 중에 qr을 덮을 커버</summary>
        [SerializeField] private GameObject _qrCover = null;
        [SerializeField] private Image _stateSignImage = null;
        [SerializeField] private Color _offColor = Color.gray;
        [SerializeField] private Color _waitingColor = Color.red;
        [SerializeField] private Color _activeColor = Color.green;

        public IObservable<Unit> OnClickStart => _startButton.OnClick;
        public IObservable<Unit> OnClickStop => _stopButton.OnClick;
        public IObservable<Unit> OnClickDisconnect => _disconnectButton.OnClick;
        public IObservable<Unit> OnClickRegenerate => _regenerateButton.OnClick;
        public IObservable<Unit> OnClickClose => _closeButton.OnClick;

        public void Show()
        {
            _root.SetActive(true);
        }
        public void Hide()
        {
            _root.SetActive(false);
        }
        public void SetQRImage(Texture qrtex)
        {
            _qrImage.texture = qrtex;
            _qrImage.enabled = qrtex != null;
        }

        public void SetQRCover(bool flag)
        {
            _qrCover.SetActive(flag);
        }

        public void SetAddressText(string text)
        {
            _address.text = text;
        }
        public void SetCode(string text)
        {
            _code.text = text;
        }
        public void SetState(PairingHostStatus status)
        {
            switch (status)
            {
                case PairingHostStatus.Hosting:
                    SetStateSign(_waitingColor, "Waiting for Device");
                    SetButtons(canStart: false, canStop: true, canDisconnect: false, canRegenerate: true);
                    break;
                case PairingHostStatus.ConnectedButNoData:
                    SetStateSign(_waitingColor, "Connected but no data");
                    SetButtons(canStart: false, canStop: true, canDisconnect: true, canRegenerate: true);
                    break;
                case PairingHostStatus.ConnectedButNoFace:
                    SetStateSign(_activeColor, "Connected but no face");
                    SetButtons(canStart: false, canStop: true, canDisconnect: true, canRegenerate: true);
                    break;
                case PairingHostStatus.ConnectedTracking:
                    SetStateSign(_activeColor, "Connected");
                    SetButtons(canStart: false, canStop: true, canDisconnect: true, canRegenerate: true);
                    break;
                default: //Idle, 그 외 case
                    SetStateSign(_offColor, "Stopped");
                    SetButtons(canStart: true, canStop: false, canDisconnect: false, canRegenerate: false);
                    break;
            }

        }
        public void SetDeviceName(string text)
        {
            _deviceName.text = text;
        }

        private void SetStateSign(Color color, string text)
        {
            _stateSignImage.color = color;
            _connectionState.text = text;
        }

        private void SetButtons(bool canStart, bool canStop, bool canDisconnect, bool canRegenerate)
        {
            _startButton.Interactable = canStart;
            _stopButton.Interactable = canStop;
            _disconnectButton.Interactable = canDisconnect;
            _regenerateButton.Interactable = canRegenerate;
        }
    }
}
