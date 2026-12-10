using Cysharp.Threading.Tasks;
using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UniRx;
using UnityEngine;

namespace LiveAppUI.Model
{
    public class PairingClientModel : IPairingClientModel, IDisposable
    {
        private const string LastHostAddressKey = "FaceLink.LastHostAddress";

        private IFaceLinkClientContext _context;
        private int _controlPort = FaceLinkPorts.DefaultControlPort;
        private CompositeDisposable _disposables = new CompositeDisposable();

        private ReactiveProperty<PairingClientStatus> _status
            = new ReactiveProperty<PairingClientStatus>();
        public IReadOnlyReactiveProperty<PairingClientStatus> Status => _status;

        private ReactiveProperty<string> _addressText = new ReactiveProperty<string>(string.Empty);
        public IReadOnlyReactiveProperty<string> AddressText => _addressText;

        private ReactiveProperty<string> _messageText = new ReactiveProperty<string>(string.Empty);
        public IReadOnlyReactiveProperty<string> MessageText => _messageText;

        private ReactiveProperty<bool> _keepScreenAwake = new ReactiveProperty<bool>();
        public IReadOnlyReactiveProperty<bool> KeepScreenAwake => _keepScreenAwake;

        public string LastHostAddress => PlayerPrefs.GetString(LastHostAddressKey, string.Empty);


        //<QRScanFields>

        /// <summary>
        /// 우리 앱 형식에 맞지 않은 QR스캔 시 메시지
        /// </summary>
        private const string UnknownQRMessage = "Invalid QR code. Try Again";
        private IFaceLinkQRScanContext _scanContext;
        public Texture ScanCameraTex => _scanContext.CameraTex;
        public int ScanCameraRotationAngle => _scanContext.CameraRotationAngle;
        public bool IsScanCameraUpsideDown => _scanContext.IsCameraUpsideDown;

        private ReactiveProperty<bool> _isScanning = new ReactiveProperty<bool>(false);
        public IReadOnlyReactiveProperty<bool> IsScanning => _isScanning;

        private Subject<(string Addres, string Code)> _onScannedInput 
            = new Subject<(string Addres, string Code)>();
        public  IObservable<(string Address, string Code)> OnScannedInput => _onScannedInput;

        /// <summary>마지막으로 읽은 QR의 후보 주소</summary>
        private IReadOnlyList<string> _scannedHosts;
        /// <summary>마지막으로 읽은 QR의 후보 포트</summary>
        private int _scannedPort;
    

        public PairingClientModel(IFaceLinkClientContext context, IFaceLinkQRScanContext scanContext)
        {
            _context = context;
            _scanContext = scanContext;

            context.State
                .CombineLatest(context.IsFaceDetected, ToStatus)
                .Subscribe(status => _status.Value = status)
                .AddTo(_disposables);

            context.HostAddress
                .Subscribe(address => _addressText.Value = address)
                .AddTo(_disposables);

            context.State
                .Select(state => state != FaceLinkClientState.Idle)
                .Subscribe(flag => _keepScreenAwake.Value = flag)
                .AddTo(_disposables);

            context.StopReason
                .Subscribe(reason => _messageText.Value = ToStopMessage(reason))
                .AddTo(_disposables);

            context.State
                .Where(state => state == FaceLinkClientState.Connected)
                .Subscribe(_ => SaveLastHostAddress(context.HostAddress.Value))
                .AddTo(_disposables);

            scanContext.IsScanning
                .Subscribe(flag => _isScanning.Value = flag)
                .AddTo(_disposables);

            scanContext.OnPayloadScanned
                .Subscribe(OnPayloadScanned)
                .AddTo(_disposables);

            scanContext.OnUnknownQRScanned
                .Subscribe(_ => _messageText.Value = UnknownQRMessage)
                .AddTo(_disposables);

            //TODO 추후 Client측 사용자편의 기능 추가 시 여기서 바인딩 ex)밝기 조절, 카메라 미리 보기 토글 등 @OH 26.12.09
        }

        //------------------------------------------------------------------------------<implements>
        public bool Connect(string address, string code)
        {
            address = address?.Trim() ?? string.Empty;
            code = code?.Trim() ?? string.Empty;

            if(IsValidAddress(address) == false)
            {
                _messageText.Value = "Check PC Host Address";
                return false;
            }
            if(TryParseCode(code, out uint codeValue) == false)
            {
                _messageText.Value = "Enter the 6-digit code shown on the PC";
                return false;
            }

            _messageText.Value = string.Empty; //이전 메시지 초기화

            //inputfield엔 첫 후보의 주소만 보임 
            //Connect 버튼 누를 시 첫 후보의 ip와 동일하면 QR스캔으로 채워진 ip를 사용한 것으로 보고
            //후보 전체를 시도하고 사용자가 임의로 고쳤으면 그 주소 하나만 시도
            if (_scannedHosts != null 
            && _scannedHosts.Count > 0 
            && address == _scannedHosts[0])
            {
                return _context.Connect(_scannedHosts, _scannedPort, codeValue);
            }

            return _context.Connect(new[] { address }, _controlPort, codeValue);
        }

        public void Disconnect()
        {
            _context.Disconnect();
        }

        public void StartScan()
        {
            _messageText.Value = string.Empty;
            if(_scanContext.StartScan() == false)
            {
                _messageText.Value = "Can't open the camera";
            }
        }
        
        public void CancelScan()
        {
            _scanContext.CancelScan();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
        //------------------------------------------------------------------------------</implements>

        /// <summary>
        /// <see cref="FaceLinkClientState"/> -> <see cref="PairingClientStatus"/> 변환 후 반환
        /// </summary>
        /// <returns>Connected case의 경우 얼굴 감지 여부에 따라 세부 case 있음</returns>
        private PairingClientStatus ToStatus(FaceLinkClientState state, bool isFaceDetected)
        {
            switch (state)
            {
                case FaceLinkClientState.Connecting:
                    return PairingClientStatus.Connecting;

                case FaceLinkClientState.Connected:
                    return isFaceDetected ? PairingClientStatus.ConnectedTracking : PairingClientStatus.ConnectedButNoFace;

                case FaceLinkClientState.Reconnecting:
                    return PairingClientStatus.Reconnecting;

                default: // Idle or exception case
                    return PairingClientStatus.Idle;
            }
        }

        /// <summary>멈춘 이유에 대한 안내문구</summary>
        /// <remarks> Rejected면 Context의 RejectReason을 함께 체크</remarks>
        private string ToStopMessage(FaceLinkClientStopReason reason)
        {
            switch (reason)
            {
                case FaceLinkClientStopReason.Unreachable:
                    return ToUnreachableMessage();

                case FaceLinkClientStopReason.Rejected:
                    return ToRejectMessage(_context.RejectReason);

                case FaceLinkClientStopReason.HostClosed:
                    return "The PC ended the connection";

                case FaceLinkClientStopReason.ConnectionLost:
                    return "Connection lost";

                default: // None or Client측에서 끊은 case
                    return string.Empty;
            }
        }

        /// <summary>거절 당했을 경우의 안내문구 </summary>
        private string ToRejectMessage(FaceLinkRejectReason reason)
        {
            switch (reason)
            {
                case FaceLinkRejectReason.WrongCode:
                    return "Wrong code";

                case FaceLinkRejectReason.TooManyAttempts:
                    return "Too many attempts. Use the new code on the PC";

                case FaceLinkRejectReason.Busy:
                    return "Another device is already connected";
                case FaceLinkRejectReason.VersionMismatch:

                    return "App versions don't match. Update both apps";

                default: //InvalidMessage 등
                    return "Connection error. Try again";
            }
        }

        /// <summary>
        /// PC에 연결이 닿지 못 했을 경우 더 세부적인 원인 안내문구
        /// </summary>
        private string ToUnreachableMessage()
        {
            switch (UnityEngine.Application.internetReachability) //지금 기기가 쓰는 네트워크 종류
            {
                case NetworkReachability.ReachableViaCarrierDataNetwork: //셀룰러 데이터 사용 중인 경우
                    return "You're on celluar data. Connect to the same Wi-Fi as the PC";

                case NetworkReachability.NotReachable:                  //wi-fi, 셀룰러 전부 끈 경우
                    return "No network connection";

                default:        //pc와 다른 wi-fi 연결 중이거나 그 외의 경우
                    return "Can't reach the PC. Check the Wi-Fi and that pairing is started on the PC";
            }

        }

        /// <summary>IPv4 주소 형식인지 체크</summary>
        /// <remarks> IPAddress.TryParse는 "1"도 0.0.0.1로 파싱하므로 점 4칸도 확인</remarks>
        private bool IsValidAddress(string address)
        {
            return IPAddress.TryParse(address, out IPAddress parsed)
                && parsed.AddressFamily == AddressFamily.InterNetwork
                && address.Split('.').Length == 4;
        }

        /// <summary>코드 형식이 숫자 6자리인지 체크 후 값으로 변화</summary>
        private bool TryParseCode(string code, out uint value)
        {
            value = 0;
            if(code.Length != 6)
            {
                return false;
            }

            return uint.TryParse(code, out value);
        }

        /// <summary>마지막으로 연결 성공한 host주소 저장</summary>
        private void SaveLastHostAddress(string address)
        {
            if(string.IsNullOrEmpty(address))
            {
                return;
            }

            PlayerPrefs.SetString(LastHostAddressKey, address);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// 우리 앱 QR을 읽고 주소 후보를 기억하고 inputfield 채우기 요청
        /// </summary>
        private void OnPayloadScanned(FaceLinkQRPayLoad payload)
        {
            _scannedHosts = payload.Hosts;
            _scannedPort = payload.ControlPort;

            _messageText.Value = "QR Scanned. Press Connect";
            _onScannedInput.OnNext((payload.Hosts[0], payload.Code.ToString("D6")));
        }
    }
}
