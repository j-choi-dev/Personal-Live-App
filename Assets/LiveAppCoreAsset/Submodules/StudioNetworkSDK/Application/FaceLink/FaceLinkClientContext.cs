using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using System;
using System.Collections.Generic;
using UniRx;

namespace StudioNetworkSDK.Application
{
    /// <summary>
    /// iPhone쪽 facelink 연결 usecase
    /// </summary>
    /// <remarks>
    /// 처음 연결 실패는 바로 멈추고 연결된 뒤 끊기면 1분 동안 재연결 시도
    /// 거절과 Bye는 다시 시도해도 결과가 같으므로 항상 멈춤
    /// </remarks>
    public class FaceLinkClientContext : IFaceLinkClientContext, IDisposable
    {
        /// <summary>재연결 실패 후 다음 시도까지 간격</summary>
        private TimeSpan _reconnectInterval = TimeSpan.FromSeconds(2);
        /// <summary>재연결을 시도를 유지할 시간</summary>
        private TimeSpan _reconnectLimit = TimeSpan.FromMinutes(1);

        private IFaceLinkClientReceiverDomain _clientReceiver;
        private IFaceLinkClientSenderDomain _clientSender;
        private IFaceFrameSenderDomain _frameSender;
        private IFaceLinkDeviceInfoDomain _deviceInfo;

        private CompositeDisposable _disposables = new CompositeDisposable();
        /// <summary>재연결 대기 타이머</summary>
        /// <remarks>새 값 or null 넣으면 이전 타이머는 취소됨</remarks>
        // SerialDisposable로 재시도타이머가 최대 하나임을 보장
        private SerialDisposable _retryTimer = new SerialDisposable();

        private ReactiveProperty<FaceLinkClientState> _state
            = new ReactiveProperty<FaceLinkClientState>(FaceLinkClientState.Idle);
        public IReadOnlyReactiveProperty<FaceLinkClientState> State => _state;

        private ReactiveProperty<FaceLinkClientStopReason> _stopReason
            = new ReactiveProperty<FaceLinkClientStopReason>(FaceLinkClientStopReason.None);
        public IReadOnlyReactiveProperty<FaceLinkClientStopReason> StopReason => _stopReason;

        private FaceLinkRejectReason _rejectReason;
        public FaceLinkRejectReason RejectReason => _rejectReason;

        private ReactiveProperty<string> _hostAddress = new ReactiveProperty<string>(string.Empty);
        public IReadOnlyReactiveProperty<string> HostAddress => _hostAddress;

        private ReactiveProperty<bool> _isFaceDetected = new ReactiveProperty<bool>(false);
        public IReadOnlyReactiveProperty<bool> IsFaceDetected => _isFaceDetected;

        /// <summary>시도할 주소list. 연결에 성공한 주소를 맨 앞으로 옮김</summary>
        private List<string> _hosts = new List<string>();
        private int _port;
        private uint _code;
        private DateTime _reconnectDeadline;

        public FaceLinkClientContext(
            IFaceLinkClientReceiverDomain clientReceiver,
            IFaceLinkClientSenderDomain clientSender,
            IFaceFrameSenderDomain frameSender,
            IFaceFrameSourceDomain frameSource,
            IFaceLinkDeviceInfoDomain deviceInfo)
        {
            _clientReceiver = clientReceiver;
            _clientSender = clientSender;
            _frameSender = frameSender;
            _deviceInfo = deviceInfo;

            _clientReceiver.OnEvent
                .Subscribe(OnClientEvent)
                .AddTo(_disposables);

            frameSource.OnFrame
                .Subscribe(OnFrame)
                .AddTo(_disposables);

            _retryTimer.AddTo(_disposables);
        }

        public bool Connect(IReadOnlyList<string> hosts, int port, uint code)
        {
            if(_state.Value != FaceLinkClientState.Idle)
            {
                return false;
            }
            if(hosts == null
            || hosts.Count == 0)
            {
                return false;  
            }

            _hosts.Clear();
            _hosts.AddRange(hosts);
            _port = port;
            _code = code;

            //상태를 먼저 바꿈 -> Connect 안에서 이벤트가 바로 와도 Connection으로 처리되도록
            _state.Value = FaceLinkClientState.Connecting;
            if(_clientReceiver.Connect(_hosts, _port) == false)
            {
                _state.Value = FaceLinkClientState.Idle;
                return false;
            }
            return true;
        }

        public void Disconnect()
        {
            if(_state.Value == FaceLinkClientState.Idle)
            {
                return;
            }

            Stop(FaceLinkClientStopReason.None);
        }

        public void Dispose()
        {
            _disposables.Dispose();

            //종료 중 UI로 보내는 알림 이벤트 발생x 연결 자원만 해제
            if(_state.Value != FaceLinkClientState.Idle)
            {
                _clientSender.Disconnect();
                _frameSender.Close();
            }
        }

        /// <summary>
        /// 얼굴 감지는 항상 갱신하고 송신은 연결됐을 때만 처리
        /// </summary>
        private void OnFrame(FaceTrackingFrame frame)
        {
            _isFaceDetected.Value = frame.IsTracking;

            if(_state.Value == FaceLinkClientState.Connected)
            {
                _frameSender.Send(in frame);
            }
        }

        /// <summary>clientEvent 분기 처리</summary>
        private void OnClientEvent(FaceLinkClientEvent cliEvent)
        {
            switch (cliEvent.Type)
            {
                case FaceLinkClientEventType.Connected:
                    OnConnected(cliEvent.HostAddress);
                    break;
                case FaceLinkClientEventType.Accepted:
                    OnAccepted(in cliEvent.Accept);
                    break;
                case FaceLinkClientEventType.Rejected:
                    _rejectReason = cliEvent.RejectReason;
                    Stop(FaceLinkClientStopReason.Rejected);
                    break;
                case FaceLinkClientEventType.Bye:
                    Stop(FaceLinkClientStopReason.HostClosed);
                    break;
                case FaceLinkClientEventType.ConnectFailed:
                    OnConnectFailed();
                    break;
                case FaceLinkClientEventType.Disconnected:
                    OnDisconnected();
                    break;
            }
        }

        /// <summary>
        /// tcp 연결됨 -> 해당 주소 기억 -> hello 송신
        /// </summary>
        private void OnConnected(string hostAddress)
        {
            //재연결 시 이 주소부터 시도
            _hosts.Remove(hostAddress);
            _hosts.Insert(0, hostAddress);
            _hostAddress.Value = hostAddress;

            _clientSender.Send(new FaceLinkHello(_code, _deviceInfo.DeviceId, _deviceInfo.DeviceName));
        }


        /// <summary>
        /// 승인됨 -> frame 송신 시작
        /// </summary>
        private void OnAccepted(in FaceLinkAccept accept)
        {
            ///udp는 tcp와 같은 주소로. port와 sessionKey는 accept에 담긴 값
            //재연결이면 새 세션 키로 다시 open
            if(_frameSender.Open(_hostAddress.Value, accept.DataPort, accept.SessionKey) == false)
            {
                Stop(FaceLinkClientStopReason.ConnectionLost);
                return;
            }

            _retryTimer.Disposable = null;
            _state.Value = FaceLinkClientState.Connected;
        }

        /// <summary>
        /// 후보 주소 전부 연결 실패
        /// </summary>
        private void OnConnectFailed()
        {
            switch(_state.Value)
            {
                case FaceLinkClientState.Connecting:
                    //처음 실패는 사용자측 문제일 가능성이 높으니 바로 알림
                    Stop(FaceLinkClientStopReason.Unreachable);
                    break;
                case FaceLinkClientState.Reconnecting:
                    ScheduleRetry();
                    break;
            }
        }

        /// <summary>
        /// 연결된 뒤 끊김
        /// </summary>
        private void OnDisconnected()
        {
            switch (_state.Value)
            {
                case FaceLinkClientState.Connecting:
                    Stop(FaceLinkClientStopReason.ConnectionLost); //승인 전에 끊김
                    break;
                case FaceLinkClientState.Connected:
                    StartReconnecting();
                    break;
                case FaceLinkClientState.Reconnecting:
                    ScheduleRetry();
                    break;
            }
        }


        /// <summary>
        /// 재연결 상태로 전환하고 바로 첫 시도
        /// </summary>
        private void StartReconnecting()
        {
            _frameSender.Close();
            _reconnectDeadline = DateTime.UtcNow + _reconnectLimit;
            _state.Value = FaceLinkClientState.Reconnecting;
            Reconnect();
        }

        /// <summary>
        /// 제한 시간 안 지났으면 설정된 interval후 재시도하고 지났으면 멈춤 
        /// </summary>
        private void ScheduleRetry()
        {
            if(DateTime.UtcNow >= _reconnectDeadline)
            {
                Stop(FaceLinkClientStopReason.ConnectionLost);
                return;
            }

           
            _retryTimer.Disposable = Observable //한 번만 알리는 타이머
                .Timer(_reconnectInterval, Scheduler.MainThreadIgnoreTimeScale)
                .Subscribe(_ => Reconnect());
        }

        private void Reconnect()
        {
            if(_clientReceiver.Connect(_hosts, _port) == false)
            {
                Stop(FaceLinkClientStopReason.ConnectionLost); // 정상 흐름에서는 생기지 않음
            }
        }

        /// <summary>
        /// 연결 및 재시도를 모두 끝내고 Idle상태로 전환
        /// </summary>
        /// <remarks>StopReason을 State보다 먼저 처리해서 State구독에서 이유를 읽을 수 있도록 함</remarks>
        private void Stop(FaceLinkClientStopReason reason)
        {
            _retryTimer.Disposable = null;
            _clientSender.Disconnect(); //이미 닫혔으면 아무 일 없음
            _frameSender.Close();
            _hostAddress.Value = string.Empty;
            _stopReason.SetValueAndForceNotify(reason); //직전과 같은 이유여도 멈출 때마다 알림
            _state.Value = FaceLinkClientState.Idle;
        }
    }
}
