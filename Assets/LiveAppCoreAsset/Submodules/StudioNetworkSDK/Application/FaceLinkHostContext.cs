using ModestTree;
using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using System.Collections.Generic;
using System;
using UniRx;
using UnityEditor.MemoryProfiler;

namespace StudioNetworkSDK.Application
{
    /// <summary>
    /// pc쪽 facelink 연결 usecase 
    /// </summary>
    public class FaceLinkHostContext : IFaceLinkHostContext, IDisposable
    {
        /// <summary> udp frame 대기 제한 시간</summary>
        private TimeSpan _frameSilennceLimit = TimeSpan.FromSeconds(1);
        /// <summary> tcp 연결 대기 제한 시간 </summary>
        private TimeSpan _connectionSilenceLimit = TimeSpan.FromSeconds(10);

        private IFaceLinkControlReceiverDomain _controlReceiver;
        private IFaceLinkControlSenderDomain _controlSender;
        private IFaceFrameReceiverDomain _frameReceiver;
        private ILocalNetworkAddressDomain _addressProvider;

        private FaceLinkPairingCode _pairingCode = new FaceLinkPairingCode();
        private CompositeDisposable _disposables = new CompositeDisposable();

        /// <summary>
        /// 승인 시점과 프레임마다 보내는 활동 신호 -> 10초 무응답 감시
        /// </summary>
        private Subject<Unit> _activity = new Subject<Unit>();

        private ReactiveProperty<FaceLinkConnectionState> _state 
            = new ReactiveProperty<FaceLinkConnectionState>(FaceLinkConnectionState.Idle);
        public IReadOnlyReactiveProperty<FaceLinkConnectionState> State => _state;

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

        public bool IsConnected => _state.Value == FaceLinkConnectionState.Connected;

        private ushort _dataport;
        private int _activeConnectionId;
        private Guid _activeDeviceId;



        public FaceLinkHostContext(
            IFaceLinkControlReceiverDomain controlReceiver,
            IFaceLinkControlSenderDomain controlSender,
            IFaceFrameReceiverDomain frameReceiver,
            IFaceFrameSourceDomain frameSource,
            ILocalNetworkAddressDomain adressProvider)
        {
            _controlReceiver = controlReceiver;
            _controlSender = controlSender;
            _frameReceiver = frameReceiver;
            _code.Value = _pairingCode.Current;
            _addressProvider = adressProvider;

            _controlReceiver.OnEvent
                .Subscribe(OnControlEvent)
                .AddTo(_disposables);

            SubscribeFrames(frameSource);
        }



        //-------------------------------------------------------<implements>

        public bool StartHosting(int controlPort, int dataPort)
        {
            if(_state.Value != FaceLinkConnectionState.Idle)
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
            if(_controlReceiver.StartListening(controlPort) == false)
            {
                _frameReceiver.StopReceiving();
                return false;
            }

            _dataport = (ushort)dataPort;
            _hostAddresses.Value = _addressProvider.GetLocalAddresses();
            RegenerateCode();
            _state.Value = FaceLinkConnectionState.Hosting;
            return true;
        }

        public void StopHosting()
        {
            if(_state.Value == FaceLinkConnectionState.Idle)
            {
                return;
            }

            _controlReceiver.StopListening(); // 이후 control 이벤트 없음
            _frameReceiver.StopReceiving();   // 세션도 함께 비워짐
            ClearActiveConnection();
            _hostAddresses.Value = Array.Empty<string>();
            _state.Value = FaceLinkConnectionState.Idle;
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

            _controlSender.Disconnect(_activeConnectionId);
        }

        public void Dispose()
        {
            StopHosting();
            _disposables.Dispose();
            _activity.Dispose();
        }
        //-------------------------------------------------------</implements>


        private void SubscribeFrames(IFaceFrameSourceDomain frameSource)
        {
            IObservable<FaceTrackingFrame> connectedFrames = frameSource.OnFrame.Where(_ => IsConnected);

            // 프레임 오면 수신 중 상태, 얼굴 감지 여부, 활동 알림
            connectedFrames
                .Subscribe(frame =>
                {
                    _isReceivingFrames.Value = true;
                    _isFaceDetected.Value = frame.IsTracking;
                    _activity.OnNext(Unit.Default);
                })
                .AddTo(_disposables);

            // 마지막 프레임 뒤로 1초 간 프레임이 오지 않는다면 수신 x 상태로 변경
            connectedFrames
                .Throttle(_frameSilennceLimit, Scheduler.MainThreadIgnoreTimeScale)
                .Subscribe(_ => _isReceivingFrames.Value = false)
                .AddTo(_disposables);

            // 마지막 활동 뒤로 10초간 아무것도 오지 않는 다면 연결된 기기 끊기
            _activity
                .Throttle(_connectionSilenceLimit, Scheduler.MainThreadIgnoreTimeScale)
                .Where(_ => IsConnected)
                .Subscribe(_ => DisconnectDevice())
                .AddTo(_disposables);
        }

        /// <summary>controlEvent 분기 처리</summary>
        private void OnControlEvent(FaceLinkControlEvent controlEvent)
        {
            switch (controlEvent.Type)
            {
                case FaceLinkControlEventType.HelloReceived:
                    OnHello(controlEvent.ConnectionId, controlEvent.ProtocolVersion, in controlEvent.Hello);
                    break;

                case FaceLinkControlEventType.InvalidMessage:
                    Reject(controlEvent.ConnectionId, FaceLinkRejectReason.InvalidMessage);
                    break;

                case FaceLinkControlEventType.Disconnected:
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
            _controlSender.Send(connectionId, new FaceLinkAccept(sessionKey, _dataport));

            _activeConnectionId = connectionId;
            _activeDeviceId = hello.DeviceId;
            _deviceName.Value = hello.DeviceName;
            _isReceivingFrames.Value = false;
            _isFaceDetected.Value = false;
            _state.Value = FaceLinkConnectionState.Connected;
            _activity.OnNext(Unit.Default); 

            if(isReplacing)
            {
                _controlSender.Disconnect(previousConnectionId);
            }
        }

        /// <summary>거절 사유 보내고 연결 끊음</summary>
        private void Reject(int connectionId, FaceLinkRejectReason reason)
        {
            _controlSender.Send(connectionId, new FaceLinkReject(reason));
            _controlSender.Disconnect(connectionId);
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
            _state.Value = FaceLinkConnectionState.Hosting;
        }

        /// <summary>활성화된 연결 상태 데이터 초기화</summary>
        private void ClearActiveConnection()
        {
            _frameReceiver.ClearSession();
            _activeConnectionId = default;
            _activeDeviceId = Guid.Empty;
            _isReceivingFrames.Value = false;
            _isFaceDetected.Value = false;
        }

    }
}
