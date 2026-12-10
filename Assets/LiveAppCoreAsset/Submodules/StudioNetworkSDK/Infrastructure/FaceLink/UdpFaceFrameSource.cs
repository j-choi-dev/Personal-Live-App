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
    /// UDP로 받은 faceframe 원본 소스를 발행하는 구현체.  (보내는 쪽 <see cref="UdpFaceFrameSender"/>)
    /// </summary>
    /// <remarks>
    /// 수신, 해석, 필터링은 백그라운드 스레드, OnNext로 발행은 메인스레드(update)에서 처리
    /// 현재 세션 키에 맞는 frame만 받고 아닌 건 버림
    /// </remarks>
    public class UdpFaceFrameSource : MonoBehaviour, IFaceFrameSourceDomain, IFaceFrameReceiverDomain
    {

        private readonly Subject<FaceTrackingFrame> _onFrame = new Subject<FaceTrackingFrame>();
        public IObservable<FaceTrackingFrame> OnFrame => _onFrame;

        //메인 스레드 전용
        private UdpClient _client;
        private CancellationTokenSource _cts;

        //두 스레드(메인, 백그라운드 수신)가 함께 쓰는 공유 자원------_lock 공유 영역 설정 후 내부에서만 접근할 것
        private object _lock = new object();
        private FaceLinkSequenceFilter _seqFilter = new FaceLinkSequenceFilter();
        private uint _sessionKey = FaceLinkSessionKey.None;
        private FaceTrackingFrame _lastestFrame;
        private bool _hasLatestFrame;
        //-------------------------------------------------------------

        public bool IsReceiving => _client != null;

        //--------------------------------------------------------<implement>
        /// <summary>
        /// 수신 시작. 이미 받는 중이면 멈춘 후 다시 시작.
        /// </summary>
        /// <returns>port 열기 성공 시 true</returns>
        public bool StartReceiving(int port)
        {
            if(IsReceiving)
            {
                Debug.LogWarning("[UdpFaceFrameSource] 이미 수신 중입니다. 먼저 StopReceiving을 호출하세요.");
                return false;
            }
            if(port < IPEndPoint.MinPort 
            || port > IPEndPoint.MaxPort)
            {
                Debug.LogWarning($"[UdpFaceFrameSource] 잘못된 범위의 포트: {port}");
                return false;
            }

            try
            {
                _client = new UdpClient(new IPEndPoint(IPAddress.Any, port));
            }
            catch(SocketException e)
            {
                Debug.LogWarning($"[UdpFaceFrameSource] 포트 {port} 열기 실패: {e.SocketErrorCode}");
                _client = null;
                return false;
            }

            _cts = new CancellationTokenSource();
            ReceiveLoop(_client, _cts.Token).Forget();
            return true;
        }

        public void StopReceiving()
        {
            if(IsReceiving == false)
            {
                return;
            }

            _cts.Cancel();
            _cts.Dispose();
            _cts = null;

            _client.Dispose();
            _client = null;

            ClearSession();
        }

        public void SetSession(uint sessionKey)
        {
            if(sessionKey == FaceLinkSessionKey.None)
            {
                ClearSession();
                return;
            }

            lock(_lock)
            {
                ResetSessionLocked(sessionKey);
            }
        }

        public void ClearSession()
        {
            lock(_lock)
            {
                ResetSessionLocked(FaceLinkSessionKey.None);
            }
        }

        /// <summary>
        /// 세션 키를 바꾸고 순서 기록과 보관 중인 frame 초기화
        /// </summary>
        /// <remarks>
        /// _lock 안에서만 호출할 것
        /// </remarks>
        private void ResetSessionLocked(uint sessionKey)
        {
            _sessionKey = sessionKey;
            _seqFilter.Reset();
            _hasLatestFrame = false;
            _lastestFrame = default;
        }
        //--------------------------------------------------------</implement>


        private void Update()
        {
            FaceTrackingFrame frame;

            lock(_lock)
            {
                if(_hasLatestFrame == false)
                {
                    return;
                }

                frame = _lastestFrame;
                _hasLatestFrame = false;
                _lastestFrame = default;
            }

            //lock 밖에서 발행하여 구독자 처리 중에 수신 스레드를 막지 않도록 함
            _onFrame.OnNext(frame);
        }
        private void OnDisable()
        {
            StopReceiving();
        }

        private async UniTaskVoid ReceiveLoop( UdpClient client, CancellationToken token )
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
                    break; // 닫는 도중 발생한 예외 -> 정상 종료로 처리
                }
                catch(SocketException e)when(e.SocketErrorCode == SocketError.ConnectionReset)
                {
                    continue; // Windows환경에서 보낸 상대가 없을 때 나는 예외 -> 무시
                }
                catch(Exception e)
                {
                    Debug.LogException(e); // 예상치 못한 예외는 기록하고 루프 종료
                    break;
                }

                HandlePacket(result.Buffer, token);
            }
        }

        private void HandlePacket(byte[] packet, CancellationToken token )
        {
            //우리 패킷이 아니면 버림
            if(FaceLinkPacketHeader.TryRead(packet, out var header) == false)
            {
                return;
            }

            if(header.MessageType != FaceLinkMessageType.Frame)
            {
                return;
            }

            if(FaceLinkFrameCodec.TryReadFrame(packet, in header, out var frame) == false)
            {
                return;
            }

            lock(_lock)
            {
                if (token.IsCancellationRequested)
                { 
                    return;
                }
                if (_sessionKey == FaceLinkSessionKey.None)
                {
                    return;
                }
                if (header.SessionKey != _sessionKey)
                {
                    return;
                }
                if (_seqFilter.TryAccept(header.Sequence) == false)
                {
                    return;
                }

                _lastestFrame = frame;
                _hasLatestFrame = true;
            }
        }


    }
}
