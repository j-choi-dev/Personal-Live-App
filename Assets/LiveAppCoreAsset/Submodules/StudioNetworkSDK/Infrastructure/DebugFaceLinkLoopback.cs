using StudioTrackingSDK.Domain;
using StudioNetworkSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// 3단계 루프백 테스트: 더미 소스 → UDP 송신 → 127.0.0.1 → UDP 수신 소스
    /// </summary>
    /// <remarks>
    /// TODO 임시 코드. 3단계 확인 후 삭제 (수신 제어는 4단계 호스트 Context, 송신은 6단계 iPhone이 대신함)
    /// </remarks>
    public class DebugFaceLinkLoopback : MonoBehaviour
    {
        [SerializeField] private DebugFaceFrameSource _debugSource = null;
        [SerializeField] private UdpFaceFrameSource _udpSource = null;
        [SerializeField] private int _port = 18831;
        [SerializeField] private uint _sessionKey = 12345;

        private UdpFaceFrameSender _sender;
        private IDisposable _subscription;

        private void OnEnable()
        {
            if (_udpSource.StartReceiving(_port, _sessionKey) == false)
            {
                return;
            }

            _sender = new UdpFaceFrameSender();
            if (_sender.Open("127.0.0.1", _port, _sessionKey) == false)
            {
                return;
            }

            // 더미가 만든 프레임을 그대로 UDP로 보낸다
            _subscription = _debugSource.OnFrame
                .Subscribe(frame => _sender.Send(frame));
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _subscription = null;

            _sender?.Dispose();
            _sender = null;

            _udpSource.StopReceiving();
        }

        [ContextMenu("제어 코덱 왕복 테스트")]
        private void TestControlCodec()
        {
            var buffer = new byte[FaceLinkControlCodec.MaxMessageSize];
            var sent = new FaceLinkHello(4213, Guid.NewGuid(), "승빈의 iPhone 테스트용 기기입니다");
            int length = FaceLinkControlCodec.WriteHello(buffer, in sent);

            ReadOnlySpan<byte> span = buffer.AsSpan(0, length);
            FaceLinkControlCodec.TryReadPayloadSize(span, out int payloadSize);
            ReadOnlySpan<byte> payload = span.Slice(FaceLinkControlCodec.LengthPrefixSize, payloadSize);
            FaceLinkPacketHeader.TryRead(payload, out var header);
            bool ok = FaceLinkControlCodec.TryReadHello(payload, in header, out var received);

            Debug.Log($"ok={ok}, 전체 {length}B, 코드={received.Code:D6}, " +
                       $"ID 일치={received.DeviceId == sent.DeviceId}, 이름=\"{received.DeviceName}\"");
        }
    }
}
