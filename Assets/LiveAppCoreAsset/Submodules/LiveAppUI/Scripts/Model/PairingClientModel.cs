using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using System;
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



        public PairingClientModel(IFaceLinkClientContext context)
        {
            _context = context;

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
            return _context.Connect(new[] { address }, _controlPort, codeValue);
        }

        public void Disconnect()
        {
            _context.Disconnect();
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
                    return "Can't reach the PC. Check the Wi-Fi and that pairing is started on the PC";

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
    }
}
