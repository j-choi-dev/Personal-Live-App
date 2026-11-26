using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using System;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// UDP 프로토콜로 faceframe을 보내는 구현체(받는 쪽 : <see cref="UdpFaceFrameSource"/>)
    /// </summary>
    /// <remarks>
    /// 메인 스레드에서만 호출할 것
    /// </remarks>
    public class UdpFaceFrameSender : IFaceFrameSenderDomain, IDisposable
    {
        /// <summary> 패킷을 쓸 버퍼 </summary>
        /// <remarks>해당 버퍼를 계속 재사용하므로 GC 부담 없음</remarks>
        private readonly byte[] _buffer = new byte[FaceLinkPacketCodec.FramePacketSize];
        private UdpClient _client;
        private IPEndPoint _target;
        private uint _sessionKey;
        private uint _sequence;

        /// <summary> 전송 실패 로그를 Open 1회당 한 번만 남기기 위한 flag </summary>
        private bool _hasLoggedSendError;
        public bool IsOpen => _client != null;

        public bool Open(string host, int port, uint sessionKey)
        {
            Close();

            if(IPAddress.TryParse(host, out var address) == false)
            {
                Debug.LogError($"[UdpFaceFrameSender]주소 형식이 잘못됐습니다. {host}");
                return false;
            }

            if(port < IPEndPoint.MinPort 
            || port > IPEndPoint.MaxPort)
            {
                Debug.LogError($"[UdpFaceFrameSender]포트 범위가 잘못됐습니다. {port}");
                return false;
            }

            try
            {
                _client = new UdpClient(address.AddressFamily);
            }
            catch(SocketException e)
            {
                Debug.LogError($"[UdpFaceFrameSender]소켓 open 실패. {e.Message}");
                Close();
                return false;
            }

            _target = new IPEndPoint(address, port);
            _sessionKey = sessionKey;
            _sequence = 0;
            _hasLoggedSendError = false;
            
            return true;
        }

        public void Close()
        {
            if(_client == null)
            {
                return;
            }

            _client.Dispose();
            _client = null;
            _target = null;
        }

        public bool Send(in FaceTrackingFrame frame)
        {
            if(_client == null)
            {
                return false;
            }

            var length = FaceLinkPacketCodec.WriteFrame(_buffer, _sessionKey, _sequence, frame);
            _sequence++; //최댓값 다음에는 0으로 돌아감

            try
            {
                _client.Send(_buffer, length, _target);
                return true;
            }
            catch(SocketException e)
            {
                if(_hasLoggedSendError == false)
                {
                    Debug.LogWarning($"[UdpFaceFrameSender] 전송 실패. {e.Message}");
                    _hasLoggedSendError = true;
                }

                return false;
            }
        }

        public void Dispose()
        {
            Close();
        }

    }
}
