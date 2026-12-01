using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using System;
using System.Collections.Generic;
using UniRx;

namespace LiveAppUI.Model
{
    public class PairingHostModel : IPairingHostModel, IDisposable
    {
        // 라벨데이터 empty처리 문자열
        private const string EmptyText = "-";
        private const string EmptyCodeText = "------";
        private const string EmptyNetworkText = "No Network";

        private IFaceLinkHostContext _context;
        private int _controlPort = FaceLinkPorts.DefaultControlPort;
        private int _dataPort = FaceLinkPorts.DefaultDataPort;
        private CompositeDisposable _disposables = new CompositeDisposable();

        private ReactiveProperty<PairingHostStatus> _status
            = new ReactiveProperty<PairingHostStatus>();
        public IReadOnlyReactiveProperty<PairingHostStatus> Status => _status;

        private ReactiveProperty<string> _qrText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> QRText => _qrText;

        private ReactiveProperty<bool> _isQRBlurred = new ReactiveProperty<bool>();
        public IReadOnlyReactiveProperty<bool> IsQRBlurred => _isQRBlurred;

        private ReactiveProperty<string> _addressText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> AddressText => _addressText;

        private ReactiveProperty<string> _codeText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> CodeText => _codeText;

        private ReactiveProperty<string> _deviceNameText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> DeviceNameText => _deviceNameText;

        public PairingHostModel (IFaceLinkHostContext context)
        {
            _context = context;

            context.State
                .CombineLatest(context.IsReceivingFrames, context.IsFaceDetected, ToStatus)
                .Subscribe(status => _status.Value = status)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.HostAddresses, context.PairingCode, ToQRText)
                .Subscribe(qrtext => _qrText.Value = qrtext)
                .AddTo(_disposables);

            context.State
                .Select(state => state == FaceLinkConnectionState.Connected)
                .Subscribe(flag => _isQRBlurred.Value = flag)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.HostAddresses, ToAddressText)
                .Subscribe(text => _addressText.Value = text)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.PairingCode, ToCodeText)
                .Subscribe(text => _codeText.Value = text)
                .AddTo(_disposables);

            context.ConnectedDeviceName
                .Select(name => string.IsNullOrEmpty(name) ? EmptyText : name)
                .Subscribe(text => _deviceNameText.Value = text)
                .AddTo(_disposables);

        }

        //---------------------------<implements> 단순 패스스루
        public bool Start()
        {
           return  _context.StartHosting(_controlPort, _dataPort);
        }
        
        public void Stop()
        {
            _context.StopHosting();
        }
        
        public void Disconnect()
        {
            _context.DisconnectDevice();
        }
        
        public void RegenerateCode()
        {
            _context.RegenerateCode();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
        //---------------------------</implements>


        /// <summary>
        /// FaceLinkConnectionState -> PairingHostStatus 변환 후 반환
        /// </summary>
        /// <remarks>Connected경우만 프레임, 얼굴 추적 여부에 따라 세부 케이스 있음</remarks>
        private PairingHostStatus ToStatus(FaceLinkConnectionState state, bool isReceivingFrames, bool isFaceDetected)
        {
            switch (state)
            {
                case FaceLinkConnectionState.Idle:
                    return PairingHostStatus.Idle;

                case FaceLinkConnectionState.Hosting:
                    return PairingHostStatus.Hosting;

                default: //Connected case
                    if(isReceivingFrames == false)
                    {
                        return PairingHostStatus.ConnectedButNoData;
                    }
                    return isFaceDetected ? PairingHostStatus.ConnectedTracking : PairingHostStatus.ConnectedButNoFace;
            }
        }

        /// <summary>
        /// (FaceLinkConnectionState, addresses, code) -> FaceLinkQRPayLoad -> string
        /// </summary>
        private string ToQRText(FaceLinkConnectionState state, IReadOnlyList<string> addresses, uint code)
        {
            if(state == FaceLinkConnectionState.Idle)
            {
                return null;
            }
            if(addresses.Count == 0)
            {
                return null;
            }

            return new FaceLinkQRPayLoad(addresses, _controlPort, code).ToText();
        }

        /// <returns>addresses[0]/addresses[1]/... : port</returns>
        private string ToAddressText(FaceLinkConnectionState state, IReadOnlyList<string> addresses)
        {
            if (state == FaceLinkConnectionState.Idle)
            {
                return EmptyText;
            }
            if (addresses.Count == 0)
            {
                return EmptyNetworkText;
            }

            return $"{string.Join(" / ", addresses)} : {_controlPort}";
        }

        /// <returns>6자리 고정에 빈칸은 왼쪽부터 0으로 채운 code 문자열</returns>
        private string ToCodeText(FaceLinkConnectionState state, uint code)
        {
            return state == FaceLinkConnectionState.Idle ? EmptyCodeText : code.ToString("D6");
        }

    }
}
