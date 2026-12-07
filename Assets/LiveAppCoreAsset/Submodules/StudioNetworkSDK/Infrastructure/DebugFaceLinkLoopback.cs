using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using System;
using System.Buffers.Binary;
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
            if (_udpSource.StartReceiving(_port) == false)
            {
                return;
            }
            _udpSource.SetSession(_sessionKey);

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

        [ContextMenu("연결 코드 규칙 테스트")]
        private void TestPairingCode()
        {
            var pairing = new FaceLinkPairingCode();
            uint first = pairing.Current;
            Debug.Log($"처음 코드: {first:D6}");

            uint wrong = (first + 1) % 1000000;
            for (int i = 1; i <= FaceLinkPairingCode.MaxFailures; i++)
            {
                var result = pairing.Check(wrong);
                Debug.Log($"{i}번째 틀림 → {result}, 현재 코드 {pairing.Current:D6}");
            }

            Debug.Log($"새 코드로 검사 → {pairing.Check(pairing.Current)}");
            Debug.Log($"세션 키 예: {FaceLinkSessionKey.Create()}, {FaceLinkSessionKey.Create()}");
        }

        [ContextMenu("세션 해제")]
        private void TestClearSession()
        {
            _udpSource.ClearSession();
            Debug.Log("[Loopback] 세션 해제 → 캐릭터가 멈춰야 함");
        }

        [ContextMenu("다른 세션 키 설정")]
        private void TestWrongSession()
        {
            _udpSource.SetSession(_sessionKey + 1);
            Debug.Log("[Loopback] 보내는 쪽과 다른 키 → 캐릭터가 멈춰야 함");
        }

        [ContextMenu("원래 세션 키 설정")]
        private void TestRestoreSession()
        {
            _udpSource.SetSession(_sessionKey);
            Debug.Log("[Loopback] 원래 키 → 다시 움직여야 함 (시퀀스 기록도 초기화됨)");
        }

        [ContextMenu("QR 텍스트 왕복 테스트")]
        private void TestQrPayload()
        {
            var sent = new FaceLinkQRPayLoad(new[] { "172.30.1.99", "192.168.0.5" }, 18830, 4213);
            string text = sent.ToText();
            bool ok = FaceLinkQRPayLoad.TryParse(text, out var received);

            Debug.Log($"텍스트: {text}");
            Debug.Log($"ok={ok}, IP={string.Join(" / ", received.Hosts)}, 포트={received.ControlPort}, 코드={received.Code:D6}");
            Debug.Log($"다른 QR → {FaceLinkQRPayLoad.TryParse("https://example.com", out _)}");
            Debug.Log($"잘못된 IP → {FaceLinkQRPayLoad.TryParse("facelink://v1?h=abc&p=18830&c=004213", out _)}");
        }

        [ContextMenu("Test Signal Codec")]
        private void TestSignalCodec()
        {
            var buffer = new byte[FaceLinkControlCodec.MaxMessageSize];
            int prefix = FaceLinkControlCodec.LengthPrefixSize;

            // 1. Bye, Ping, Pong: 쓰고 읽기 → 모두 성공해야 함
            var signals = new[] { FaceLinkMessageType.Bye, FaceLinkMessageType.Ping, FaceLinkMessageType.Pong };
            foreach (var type in signals)
            {
                int written = FaceLinkControlCodec.WriteSignal(buffer, type);

                bool sizeOk = FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize);
                ReadOnlySpan<byte> payload = buffer.AsSpan(prefix, payloadSize);
                bool headerOk = FaceLinkPacketHeader.TryRead(payload, out FaceLinkPacketHeader header);
                bool signalOk = FaceLinkControlCodec.TryReadSignal(payload, in header);

                Debug.Log($"[1] {type}: written={written}, size={sizeOk}, header={headerOk}, signal={signalOk}, readType={header.MessageType}");
            }

            // 2. 신호가 아닌 메시지(Accept)를 신호로 읽기 → 실패해야 함
            {
                FaceLinkControlCodec.WriteAccept(buffer, new FaceLinkAccept(1, FaceLinkPorts.DefaultDataPort));
                FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize);
                ReadOnlySpan<byte> payload = buffer.AsSpan(prefix, payloadSize);
                FaceLinkPacketHeader.TryRead(payload, out FaceLinkPacketHeader header);

                Debug.Log($"[2] Accept as signal: {FaceLinkControlCodec.TryReadSignal(payload, in header)} (expected False)");
            }

            // 3. 본문이 붙은 Ping (구버전이 신버전 신호를 받은 상황) → 실패해야 함
            {
                FaceLinkControlCodec.WriteSignal(buffer, FaceLinkMessageType.Ping);
                // 길이 칸을 헤더 + 1바이트로 조작하고 본문 1바이트 추가
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(0, prefix), (ushort)(FaceLinkPacketHeader.Size + 1));
                buffer[prefix + FaceLinkPacketHeader.Size] = 0xFF;

                FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize);
                ReadOnlySpan<byte> payload = buffer.AsSpan(prefix, payloadSize);
                FaceLinkPacketHeader.TryRead(payload, out FaceLinkPacketHeader header);

                Debug.Log($"[3] Ping with body: {FaceLinkControlCodec.TryReadSignal(payload, in header)} (expected False)");
            }

            // 4. 신호가 아닌 type으로 WriteSignal → 예외가 나야 함
            try
            {
                FaceLinkControlCodec.WriteSignal(buffer, FaceLinkMessageType.Hello);
                Debug.LogError("[4] Hello as signal: 예외가 안 남 (실패)");
            }
            catch (ArgumentException e)
            {
                Debug.Log($"[4] Hello as signal: ArgumentException 발생 (성공) - {e.Message}");
            }
        }
    }
}
