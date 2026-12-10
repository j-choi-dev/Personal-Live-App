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

        //<QRScan Field>
        [SerializeField] private GameObject _scanRoot = null; //스캔 오버레이 화면 root
        [SerializeField] private RawImage _scanImage = null;  //카메라 렌더 영상
        [SerializeField] private ObservableButton _cancelScanBtn = null;
        //</QRScan Field>
        public IObservable<Unit> OnClickConnect => _connectBtn.OnClick;
        public IObservable<Unit> OnClickDisconnect => _disconnectBtn.OnClick;
        public IObservable<Unit> OnClickQRScan => _qrScanBtn.OnClick;
        public IObservable<Unit> OnClickClose => _closeBtn.OnClick;
        public IObservable<Unit> OnClickCancelScan => _cancelScanBtn.OnClick;

        public string AddressInputText => _addressInput.Text;
        public string CodeInputText => _codeInput.Text;


        //-------------------------------------------------------<implements>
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

        public void SetCodeInputText(string text)
        {
            _codeInput.SetTextWithoutNotify(text); //QRScan 시 자동으로 채워지는 거라 이벤트 발행x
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

        public void ShowScanner(Texture cameraTex)
        {
            _scanImage.texture = cameraTex;
            _scanRoot.SetActive(true);
        }

        public void HideScanner()
        {
            _scanRoot.SetActive(false);
            _scanImage.texture = null; 
        }
        public void SetScannerOrientation(int rotationAngle, bool isUpsideDown)
        {
            Texture tex = _scanImage.texture;
            if(tex == null)
            {
                return;
            }

            RectTransform imageRect = _scanImage.rectTransform;
            // 카메라 영상은 기기 방향과 다르게 돌아가 있으므로 반대 방향으로 돌림
            imageRect.localEulerAngles = new Vector3(0.0f, 0.0f, -rotationAngle);
            //위 아래가 뒤집힌 경우 텍스쳐 좌표를 통해 보정
            _scanImage.uvRect = isUpsideDown ? new Rect(0.0f, 1.0f, 1.0f, -1.0f) : new Rect(0.0f, 0.0f, 1.0f, 1.0f);

            //90도나 270도로 돌리면 화면에 보이는 가로 세로가 바뀜
            bool isSide = rotationAngle % 180 != 0;
            float showWidth = isSide ? tex.height : tex.width;
            float showHeight = isSide ? tex.width : tex.height;

            // 화면을 가득 채울 배율 계산(비율은 유지하고 남는 쪽은 화면 밖으로)
            Vector2 parentSize = ((RectTransform)imageRect.parent).rect.size;
            float scale = Mathf.Max(parentSize.x / showWidth, parentSize.y / showHeight);

            // 크기는 돌리기 전 기준으로 지정
            imageRect.sizeDelta = new Vector2(tex.width * scale, tex.height * scale);
        }
        //-------------------------------------------------------</implements>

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
