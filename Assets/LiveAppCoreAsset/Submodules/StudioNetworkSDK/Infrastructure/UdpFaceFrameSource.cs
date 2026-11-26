using StudioTrackingSDK.Domain;
using StudioNetworkSDK.Domain;
using Cysharp.Threading.Tasks;
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// UDP로 받은 faceframe 원본 소스를 발행하는 구현체 (보내는 쪽 : <see cref="UdpFaceFrameSender"/>)
    /// </summary>
    /// <remarks>
    /// 수신, 해석, 필터링은 백그라운드 스레드, OnNext로 발행은 메인스레드(update)에서 처리
    /// 여러 개 도착 시 가장 최신 1개만 발행
    /// </remarks>
    public class UdpFaceFrameSource : MonoBehaviour, IFaceFrameSourceDomain
    {

        private readonly Subject<FaceTrackingFrame> _onFrame = new Subject<FaceTrackingFrame>();
        public IObservable<FaceTrackingFrame> OnFrame => _onFrame;

        //메인 스레드 전용
        private UdpClient _client;
        private CancellationTokenSource _cts;

        // 두 스레드가 함께 쓰는 공유 영역으로 반드시 _lock 안에서만 접근할 것.
        private readonly object _lock = new object();
        private FaceTrackingFrame _lastestFrame;
        private bool _hasLatestFrame;

        public bool IsReceiving => _client != null;

        /// <summary>
        /// 수신 시작. 이미 받는 중이면 멈춘 후 다시 시작.
        /// </summary>
        /// <returns>port 열기 성공 시 true</returns>
        public bool StartReceiving(int port, uint sessionKey)
        {
            StopReceiving();

            try
            {
                _client = new UdpClient(new IPEndPoint(IPAddress.Any, port));
            }
            catch(SocketException e)
            {
                Debug.LogError($"[UdpFaceFrameSource] {port}포트를 열지 못했습니다. 다른 프로그램이 사용 중일 수 있습니다. {e.Message}");
                _client = null;
                return false;
            }

            _cts = new CancellationTokenSource();

            ReceiveLoop(_client, sessionKey, new FaceLinkSequenceFilter(), _cts.Token).Forget();
            return true;
        }

        /// <summary>수신 정지</summary>
        public void StopReceiving()
        {
            if(_client == null)
            {
                return;
            }

            //취소 표시 -> 소켓 닫기(대기 중인 ReceiveAsyn가 예외로 풀림) -> 최신 frame 보관한 데이터 초기화
            _cts.Cancel();
            _client.Dispose();

            lock(_lock)
            {
                _hasLatestFrame = false;
                _lastestFrame = default;
                _client = null;
            }
        }

        private void OnDisable()
        {
            StopReceiving();
        }

        private void Update()
        {
            if(_client == null)
            {
                return;
            }

            FaceTrackingFrame frame;

            lock(_lock)
            {
                if(_hasLatestFrame == false)
                {
                    return;
                }

                frame = _lastestFrame;
                _hasLatestFrame = false;
            }

            //lock 밖에서 발행하여 구독자 처리 중에 수신 스레드를 막지 않도록 함
            _onFrame.OnNext(frame);
        }


        private async UniTaskVoid ReceiveLoop(
            UdpClient client,
            uint sessionKey,
            FaceLinkSequenceFilter seqFilter,
            CancellationToken token )
        {
            await UniTask.SwitchToThreadPool();

            while(token.IsCancellationRequested == false)
            {
                UdpReceiveResult result;

                try
                {
                    result = await client.ReceiveAsync();
                }
                catch(ObjectDisposedException)
                {
                    break; // StopReceiving에서 소켓을 닫음 -> 정상 종료
                }
                catch(SocketException)when(token.IsCancellationRequested)
                {
                    break; // IsCancellationRequested 예외 -> 정상 종료
                }
                catch(SocketException e)when(e.SocketErrorCode == SocketError.ConnectionReset)
                {
                    continue; // Windows 연결 재설정 알림 -> 무시하고 계속 받음
                }
                catch(Exception e)
                {
                    Debug.LogException(e); // 예상치 못한 예외는 기록하고 루프 종료
                }

                HandlePacket(result.Buffer, sessionKey, seqFilter, token);
            }
        }

        private void HandlePacket(
            byte[] packet,
            uint sessionKey,
            FaceLinkSequenceFilter seqFilter,
            CancellationToken token )
        {
            //우리 패킷이 아니면 버림
            if(FaceLinkPacketCodec.TryReadHeader(packet, out var header) == false)
            {
                return;
            }

            if(header.MessageType != FaceLinkMessageType.Frame)
            {
                return;
            }

            //승인되지 않은 세션은 버림
            if(header.SessionKey != sessionKey)
            {
                return;
            }

            if(FaceLinkPacketCodec.TryReadFrame(packet, header, out var frame) == false)
            {
                return;
            }

            //오래된 패킷 or 중복 패킷이면 버리고 해석 성공한 패킷만 번호를 갱신
            if(seqFilter.TryAccept(header.Sequence) == false)
            {
                return;
            }

            lock(_lock)
            {
                if(token.IsCancellationRequested)
                {
                    return;
                }

                _lastestFrame = frame;
                _hasLatestFrame = true;
            }
        }
    }
}
