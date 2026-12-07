using LiveAppUI.Presenter;
using System;
using TMPro;
using UniRx;
using UnityEngine.UI;
using UnityEngine;

namespace LiveAppUI.View
{
    public class PairingClientView : MonoBehaviour, IPairingClientView
    {
        [SerializeField] private GameObject _root = null;
        [SerializeField] private ObservableButton _connectBtn = null;
        [SerializeField] private ObservableButton _disconnectBtn = null;
        [SerializeField] private ObservableButton _qrScanBtn = null;
        [SerializeField] private ObservableButton _closeBtn = null;
        [SerializeField] private ObservableInput _addressInput = null;
        [SerializeField] private ObservableInput _codeInput = null;
        [SerializeField] private TMP_Text _message = null;
        [SerializeField] private TMP_Text _connectionState = null;

        [SerializeField] private Image _stateSignImage = null;
        [SerializeField] private Color _offColor = Color.gray;
        [SerializeField] private Color _waitingColor = Color.red;
        [SerializeField] private Color _activeColor = Color.green;

        public IObservable<Unit> OnClickConnect => _connectBtn.OnClick;
        public IObservable<Unit> OnClickDisconnect => _disconnectBtn.OnClick;
        public IObservable<Unit> OnClickQRScan => _qrScanBtn.OnClick;
        public IObservable<Unit> OnClickClose => _closeBtn.OnClick;

        public string AddressInputText => _addressInput.Text;
        public string CodeInputText => _codeInput.Text;


        public void Show()
        {
            _root.SetActive(true);
        }

        public void Hide()
        {
            _root.SetActive(false);
        }

        public void SetAddressInputText(string text)
        {
            _addressInput.SetTextWithoutNotify(text); // 미리 채우는 용도라 이벤트 발행 x
        }
       
        public void SetMessageText(string text)
        {
            _message.text = text;
        }
        
        public void SetState(LiveAppUI.Model.PairingClientStatus status)
        {
            switch (status)
            {
                case Model.PairingClientStatus.Connecting:
                    SetStateSign(_waitingColor, "Connecting..");
                    SetButtons(isIdle : false);
                    break;
                case Model.PairingClientStatus.Reconnecting:
                    SetStateSign(_waitingColor, "Reconnecting..");
                    SetButtons(isIdle: false);
                    break;
                case Model.PairingClientStatus.ConnectedButNoFace:
                    SetStateSign(_activeColor, "Connected But No Face");
                    SetButtons(isIdle: false);
                    break;
                case Model.PairingClientStatus.ConnectedTracking:
                    SetStateSign(_activeColor, "Connected");
                    SetButtons(isIdle: false);
                    break;
                default:
                    SetStateSign(_offColor, "Not Connected");
                    SetButtons(isIdle: true);
                    break;
            }
        }

        public void SetScreenAwake(bool flag)
        {
            Screen.sleepTimeout = flag ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        private void SetStateSign(Color color, string text)
        {
            _stateSignImage.color = color;
            _connectionState.text = text;
        }

        /// <summary>Idle상태일 때만 입력과 연결이 가능하고 그 외에는 연결 해제만 가능</summary>
        private void SetButtons(bool isIdle)
        {
            _connectBtn.Interactable = isIdle;
            _qrScanBtn.Interactable = isIdle;
            _addressInput.Interactable = isIdle;
            _codeInput.Interactable = isIdle;
            _disconnectBtn.Interactable = isIdle == false;
        }
    }
}
