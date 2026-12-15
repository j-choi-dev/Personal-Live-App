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
                .CombineLatest(context.IsReceivingFrames, context.IsFaceDetected, AppStatusToUIStatus)
                .Subscribe(status => _status.Value = status)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.HostAddresses, context.PairingCode, AppDataToUIQRText)
                .Subscribe(qrtext => _qrText.Value = qrtext)
                .AddTo(_disposables);

            context.State
                .Select(state => state == FaceLinkHostState.Connected)
                .Subscribe(flag => _isQRBlurred.Value = flag)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.HostAddresses, AppDataToUIAddressText)
                .Subscribe(text => _addressText.Value = text)
                .AddTo(_disposables);

            context.State
                .CombineLatest(context.PairingCode, AppDataToUICodeText)
                .Subscribe(text => _codeText.Value = text)
                .AddTo(_disposables);

            context.ConnectedDeviceName
                .Select(name => string.IsNullOrEmpty(name) ? EmptyText : name)
                .Subscribe(text => _deviceNameText.Value = text)
                .AddTo(_disposables);

        }

        //---------------------------<implements> 단순 패스스루
        public bool TryStartHosting()
        {
           return  _context.StartHosting(_controlPort, _dataPort);
        }
        
        public void StopHosting()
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
        /// Application Layer의 FaceLinkHostState -> UI Layer의 PairingHostStatus로 변환 후 반환
        /// </summary>
        /// <remarks>Connected경우만 프레임, 얼굴 추적 여부에 따라 세부 케이스 있음</remarks>
        private PairingHostStatus AppStatusToUIStatus(FaceLinkHostState state, bool isReceivingFrames, bool isFaceDetected)
        {
            switch (state)
            {
                case FaceLinkHostState.Idle:
                    return PairingHostStatus.Idle;

                case FaceLinkHostState.Hosting:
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
        /// (FaceLinkHostState, addresses, code) -> FaceLinkQRPayLoad -> string
        /// </summary>
        private string AppDataToUIQRText(FaceLinkHostState state, IReadOnlyList<string> addresses, uint code)
        {
            if(state == FaceLinkHostState.Idle)
            {
                return null;
            }
            if(addresses.Count == 0)
            {
                return null;
            }

            return new FaceLinkQRPayLoad(addresses, _controlPort, code).ToText();
        }

        /// <summary>
        /// FaceLinkHostState와 address들을 "IP: Port" 변환 후 반환
        /// </summary>
        private string AppDataToUIAddressText(FaceLinkHostState state, IReadOnlyList<string> addresses)
        {
            if (state == FaceLinkHostState.Idle)
            {
                return EmptyText;
            }
            if (addresses.Count == 0)
            {
                return EmptyNetworkText;
            }

            return $"{addresses[0]} : {_controlPort}";
        }

        /// <returns>6자리 고정에 빈칸은 왼쪽부터 0으로 채운 code 문자열</returns>
        private string AppDataToUICodeText(FaceLinkHostState state, uint code)
        {
            return state == FaceLinkHostState.Idle ? EmptyCodeText : code.ToString("D6");
        }

    }
}
