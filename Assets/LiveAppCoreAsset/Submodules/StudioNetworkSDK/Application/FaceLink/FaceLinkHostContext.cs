using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using System;
using System.Collections.Generic;
using UniRx;

namespace StudioNetworkSDK.Application
{
    /// <summary>
    /// pc쪽 facelink 연결 usecase 
    /// </summary>
    public class FaceLinkHostContext : IFaceLinkHostContext, IDisposable
    {
        /// <summary> udp frame 대기 제한 시간</summary>
        private TimeSpan _frameSilennceLimit = TimeSpan.FromSeconds(1);

        private IFaceLinkHostReceiverDomain _hostReceiver;
        private IFaceLinkHostSenderDomain _hostSender;
        private IFaceFrameReceiverDomain _frameReceiver;
        private ILocalNetworkAddressDomain _addressProvider;

        private FaceLinkPairingCode _pairingCode = new FaceLinkPairingCode();
        private CompositeDisposable _disposables = new CompositeDisposable();

        private ReactiveProperty<FaceLinkHostState> _state 
            = new ReactiveProperty<FaceLinkHostState>(FaceLinkHostState.Idle);
        public IReadOnlyReactiveProperty<FaceLinkHostState> State => _state;

        private ReactiveProperty<uint> _code = new ReactiveProperty<uint>();
        public IReadOnlyReactiveProperty<uint> PairingCode => _code;

        private ReactiveProperty<string> _deviceName = new ReactiveProperty<string>(string.Empty);
        public IReadOnlyReactiveProperty<string> ConnectedDeviceName => _deviceName;

        private ReactiveProperty<bool> _isReceivingFrames = new ReactiveProperty<bool>(false);
        public IReadOnlyReactiveProperty<bool> IsReceivingFrames => _isReceivingFrames;

        private ReactiveProperty<bool> _isFaceDetected = new ReactiveProperty<bool>(false);
        public IReadOnlyReactiveProperty<bool> IsFaceDetected => _isFaceDetected;

        private readonly ReactiveProperty<IReadOnlyList<string>> _hostAddresses
            = new ReactiveProperty<IReadOnlyList<string>>(Array.Empty<string>());
        public IReadOnlyReactiveProperty<IReadOnlyList<string>> HostAddresses => _hostAddresses;

        public bool IsConnected => _state.Value == FaceLinkHostState.Connected;

        private ushort _dataport;
        private int _activeConnectionId;
        private Guid _activeDeviceId;



        public FaceLinkHostContext(
            IFaceLinkHostReceiverDomain hostReceiver,
            IFaceLinkHostSenderDomain hostSender,
            IFaceFrameReceiverDomain frameReceiver,
            IFaceFrameSourceDomain frameSource,
            ILocalNetworkAddressDomain adressProvider)
        {
            _hostReceiver = hostReceiver;
            _hostSender = hostSender;
            _frameReceiver = frameReceiver;
            _code.Value = _pairingCode.Current;
            _addressProvider = adressProvider;

            _hostReceiver.OnEvent
                .Subscribe(OnControlEvent)
                .AddTo(_disposables);

            SubscribeFrames(frameSource);
        }



        //-------------------------------------------------------<implements>

        public bool StartHosting(int controlPort, int dataPort)
        {
            if(_state.Value != FaceLinkHostState.Idle)
            {
                return false;
            }
            if(dataPort < 1 || dataPort > ushort.MaxValue)
            {
                return false;
            }
            if(_frameReceiver.StartReceiving(dataPort) == false)
            {
                return false;
            }
            if(_hostReceiver.StartListening(controlPort) == false)
            {
                _frameReceiver.StopReceiving();
                return false;
            }

            _dataport = (ushort)dataPort;
            _hostAddresses.Value = _addressProvider.GetLocalAddresses();
            RegenerateCode();
            _state.Value = FaceLinkHostState.Hosting;
            return true;
        }

        public void StopHosting()
        {
            if(_state.Value == FaceLinkHostState.Idle)
            {
                return;
            }


            CloseNetwork();
            ClearActiveConnection();
            _hostAddresses.Value = Array.Empty<string>();
            _state.Value = FaceLinkHostState.Idle;
        }

        public void RegenerateCode()
        {
            _pairingCode.Regenerate();
            _code.Value = _pairingCode.Current;
        }

        public void DisconnectDevice()
        {
            if(IsConnected == false)
            {
                return;
            }

            //Client가 Bye를 읽고 닫으면 DIsconnected이벤트로 Hosting전환
            _hostSender.SendBye(_activeConnectionId);
        }

        public void Dispose()
        {
            _disposables.Dispose();

            //종료 중에는 UI로 가는 알림이벤트 없이 네트워크 자원만 닫음
            //씬 종료 시 View가 먼저 파괴되면 nullexeption 발생할 수도 있기 때문 @OH 26.12.11
            if(_state.Value != FaceLinkHostState.Idle)
            {
                CloseNetwork();
            }

        }
        //-------------------------------------------------------</implements>


        private void SubscribeFrames(IFaceFrameSourceDomain frameSource)
        {
            IObservable<FaceTrackingFrame> connectedFrames = frameSource.OnFrame.Where(_ => IsConnected);

            // 프레임 오면 수신 중 상태, 얼굴 감지 여부
            connectedFrames
                .Subscribe(frame =>
                {
                    _isReceivingFrames.Value = true;
                    _isFaceDetected.Value = frame.IsTracking;
                })
                .AddTo(_disposables);

            // 마지막 프레임 뒤로 1초 간 프레임이 오지 않는다면 수신 x 상태로 변경
            connectedFrames
                .Throttle(_frameSilennceLimit, Scheduler.MainThreadIgnoreTimeScale)
                .Subscribe(_ => _isReceivingFrames.Value = false)
                .AddTo(_disposables);
        }

        /// <summary>controlEvent 분기 처리</summary>
        private void OnControlEvent(FaceLinkHostEvent controlEvent)
        {
            switch (controlEvent.Type)
            {
                case FaceLinkHostEventType.HelloReceived:
                    OnHello(controlEvent.ConnectionId, controlEvent.ProtocolVersion, in controlEvent.Hello);
                    break;

                case FaceLinkHostEventType.InvalidMessage:
                    Reject(controlEvent.ConnectionId, FaceLinkRejectReason.InvalidMessage);
                    break;

                case FaceLinkHostEventType.Disconnected:
                    OnDisconnected(controlEvent.ConnectionId);
                    break;
            }
        }

        /// <summary>hello 상태 전환</summary>
        /// <remarks>
        /// 같은 연결의 중복 hello -> 버젼 -> 사용 중 -> 코드 검증 결과
        /// </remarks>
        private void OnHello(int connectionId, byte protocolVersion, in FaceLinkHello hello)
        {
            if(IsConnected && connectionId == _activeConnectionId)
            {
                return; // 이미 승인된 연결
            }
            if(protocolVersion != FaceLinkPacketHeader.CurrentVersion)
            {
                Reject(connectionId, FaceLinkRejectReason.VersionMismatch);
                return;
            }
            if(IsConnected && hello.DeviceId != _activeDeviceId)
            {
                Reject(connectionId, FaceLinkRejectReason.Busy);
                return;
            }

            //같은 기기의 재접속도 코드를 확인하고 결과 분기
            switch (_pairingCode.Check(hello.Code))
            {
                case FaceLinkCodeCheckResult.Match:
                    Accept(connectionId, in hello);
                    break;
                case FaceLinkCodeCheckResult.Wrong:
                    Reject(connectionId, FaceLinkRejectReason.WrongCode);
                    break;
                case FaceLinkCodeCheckResult.TooManyAttempts:
                    _code.Value = _pairingCode.Current; // 코드가 바뀌었으니 화면도 갱신
                    Reject(connectionId, FaceLinkRejectReason.TooManyAttempts);
                    break;
            }

        }

        /// <summary>
        /// 승인 상태로 전환하고 같은 기기의 재접속이면 세션 재생성
        /// </summary>
        private void Accept(int connectionId, in FaceLinkHello hello)
        {
            bool isReplacing = IsConnected; //여기까지 진입했다면 같은 기기의 재접속인 상태
            int previousConnectionId = _activeConnectionId;

            //세션을 먼저 설정하고 승인을 보내야 승인 직후 오는 첫 프레임을 놓치지 않음
            uint sessionKey = FaceLinkSessionKey.Create();
            _frameReceiver.SetSession(sessionKey);
            _hostSender.Send(connectionId, new FaceLinkAccept(sessionKey, _dataport));

            _activeConnectionId = connectionId;
            _activeDeviceId = hello.DeviceId;
            _deviceName.Value = hello.DeviceName;
            _isReceivingFrames.Value = false;
            _isFaceDetected.Value = false;
            _state.Value = FaceLinkHostState.Connected;

            if(isReplacing)
            {
                _hostSender.Disconnect(previousConnectionId);
            }
        }

        /// <summary>거절 사유 보내고 연결 끊음</summary>
        private void Reject(int connectionId, FaceLinkRejectReason reason)
        {
            _hostSender.Send(connectionId, new FaceLinkReject(reason));
            _hostSender.Disconnect(connectionId);
        }

        /// <summary>연결 끊고 대기 상태로 전환</summary>
        private void OnDisconnected(int connectionId)
        {
            if(IsConnected == false
            || connectionId != _activeConnectionId)
            {
                return; //승인 전 연결이나 교체된 옛 연결의 끊김은 무시
            }

            ClearActiveConnection();
            _state.Value = FaceLinkHostState.Hosting;
        }

        /// <summary>활성화된 연결 상태 데이터 초기화</summary>
        private void ClearActiveConnection()
        {
            _frameReceiver.ClearSession();
            _activeConnectionId = default;
            _activeDeviceId = Guid.Empty;
            _deviceName.Value = string.Empty;
            _isReceivingFrames.Value = false;
            _isFaceDetected.Value = false;
        }

        /// <summary>
        /// 연결된 client에 종료를 알리고 control(tcp),frame(udp)수신 멈춤
        /// </summary>
        /// <remarks>상태 값은 바꾸지 않음 -> 알림x</remarks>
        private void CloseNetwork()
        {
            if(IsConnected)
            {
                //의도적인 종료 알림 -> 그래야 해당 client가 자동 재연결 안 함
                _hostSender.SendBye(_activeConnectionId);
            }

            _hostReceiver.StopListening(); //control(tcp) stop ->이벤트 발행x
            _frameReceiver.StopReceiving();//frame(udp) stop 
        }

    }
}
