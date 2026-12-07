using Cysharp.Threading.Tasks;
using StudioNetworkSDK.Domain;
using StudioTrackingSDK.Domain;
using StudioTrackingSDK.Infrastructure;
using System;
using System.IO;
using System.Net.Sockets;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// iPhone 자리를 대신하는 FaceLink 테스트 클라이언트 (임시, 6단계 iPhone 클라이언트 전까지)
    /// </summary>
    /// <remarks>
    /// 모든 처리는 메인 스레드 (Unity에서 시작한 await는 메인 스레드로 돌아온다)
    /// 같은 오브젝트에 여러 개 붙여 같은 기기 재접속·다른 기기(Busy)를 시험할 수 있다
    /// </remarks>
    public class DebugFaceLinkClient : MonoBehaviour
    {
        [SerializeField] private DebugFaceFrameSource _debugSource = null;
        [SerializeField] private string _host = "127.0.0.1";
        [SerializeField] private int _controlPort = FaceLinkPorts.DefaultControlPort;

        [Tooltip("시작기 로그에 찍힌 연결 코드 6자리")]
        [SerializeField] private string _code = "";

        [SerializeField] private string _deviceName = "테스트 iPhone";

        [Tooltip("비워 두면 처음 접속할 때 만들어 채운다. 값이 같으면 같은 기기로 취급된다")]
        [SerializeField] private string _deviceId = "";

        [SerializeField] private bool _pauseFrames = false;
        [SerializeField] private bool _pausePing = false; // 추가

        private const int PingIntervalMS = 2000; // 추가: 실제 Client와 같은 간격

        private TcpClient _tcp;
        private UdpFaceFrameSender _sender;
        private IDisposable _frameSubscription;
        private float _connectStartTime;
        private int _pongCount; // 추가: 받은 Pong 수 (끊길 때 로그)

        // ───────── 메뉴 ─────────

        [ContextMenu("접속")]
        private void Connect()
        {
            ConnectAndRun(sendHello: true).Forget();
        }

        [ContextMenu("접속만 하기 (Hello 안 보냄)")]
        private void ConnectWithoutHello()
        {
            ConnectAndRun(sendHello: false).Forget();
        }

        [ContextMenu("끊기")]
        private void Disconnect()
        {
            if (_tcp == null)
            {
                Log("접속 중이 아니에요.");
                return;
            }
            _tcp.Close(); // 읽기가 예외로 끝나며 ConnectAndRun의 finally에서 정리된다
        }

        [ContextMenu("프레임 전송 멈춤/재개")]
        private void TogglePauseFrames()
        {
            _pauseFrames = !_pauseFrames;
            Log(_pauseFrames ? "프레임 전송 멈춤" : "프레임 전송 재개");
        }

        [ContextMenu("Ping 전송 멈춤/재개")] // 추가
        private void TogglePausePing()
        {
            _pausePing = !_pausePing;
            Log(_pausePing ? "Ping 멈춤 (5초 뒤 Host가 끊어야 함)" : "Ping 재개");
        }

        private void OnDisable()
        {
            _tcp?.Close();
        }

        // ───────── 접속과 수신 ─────────

        private async UniTaskVoid ConnectAndRun(bool sendHello)
        {
            if (_tcp != null)
            {
                Log("이미 접속 중이에요. 먼저 끊으세요.");
                return;
            }

            FaceLinkHello hello = default;
            if (sendHello && TryCreateHello(out hello) == false) return;

            var tcp = new TcpClient { NoDelay = true };
            _tcp = tcp;
            _connectStartTime = Time.realtimeSinceStartup;
            _pongCount = 0;

            try
            {
                await tcp.ConnectAsync(_host, _controlPort);
                Log($"TCP 접속됨 ({_host}:{_controlPort})");

                NetworkStream stream = tcp.GetStream();
                var buffer = new byte[FaceLinkControlCodec.MaxMessageSize];

                if (sendHello)
                {
                    int length = FaceLinkControlCodec.WriteHello(buffer, in hello);
                    stream.Write(buffer, 0, length);
                    Log($"Hello 보냄 (코드 {hello.Code:D6}, 기기 ID {hello.DeviceId})");
                }

                // 응답과 끊김을 기다린다. 받을 메시지가 없어도 계속 읽어야 끊김을 알 수 있다
                while (true)
                {
                    if (await ReadExactly(stream, buffer, FaceLinkControlCodec.LengthPrefixSize) == false)
                    {
                        Log("읽기 종료: 상대가 닫음(0바이트, FIN)"); // 임시
                        break;
                    }
                    if (FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize) == false)
                    {
                        Log("길이 칸이 비정상이에요.");
                        break;
                    }
                    if (await ReadExactly(stream, buffer, payloadSize) == false)
                    {
                        Log("읽기 종료: 본문 읽는 중 상대가 닫음"); // 임시
                        break;
                    }

                    HandleMessage(buffer, payloadSize);
                }
            }
            catch (SocketException e)
            {
                Log($"접속 실패: {e.SocketErrorCode}");
            }
            catch (IOException e)
            {
                // 상대가 끊음, 또는 끊기 메뉴로 닫음
                Log($"읽기 종료: IOException {e.Message}"); // 임시
            }
            catch (ObjectDisposedException)
            {
                // 끊기 메뉴로 닫음
                Log("읽기 종료: ObjectDisposedException (내가 닫음)"); // 임시
            }
            finally
            {
                float elapsed = Time.realtimeSinceStartup - _connectStartTime;
                StopSendingFrames();
                tcp.Close();
                _tcp = null;
                Log($"연결 끊김 (접속 시도 후 {elapsed:F1}초, 받은 Pong {_pongCount}회)");
            }
        }

        private bool TryCreateHello(out FaceLinkHello hello)
        {
            hello = default;

            if (uint.TryParse(_code, out uint code) == false || code > 999999)
            {
                Log("연결 코드 6자리를 입력하세요.");
                return false;
            }

            if (string.IsNullOrEmpty(_deviceId))
            {
                _deviceId = Guid.NewGuid().ToString(); // Inspector에 남아서 다음 접속에도 같은 기기가 된다
            }
            if (Guid.TryParse(_deviceId, out Guid deviceId) == false)
            {
                Log("기기 ID 형식이 잘못됐어요. 비우면 새로 만들어요.");
                return false;
            }

            hello = new FaceLinkHello(code, deviceId, _deviceName);
            return true;
        }

        /// <summary>
        /// 받은 메시지 하나 처리 (Span을 쓰므로 async 함수 밖에 둔다)
        /// </summary>
        private void HandleMessage(byte[] buffer, int payloadSize)
        {
            var payload = new ReadOnlySpan<byte>(buffer, 0, payloadSize);
            if (FaceLinkPacketHeader.TryRead(payload, out var header) == false)
            {
                Log("헤더를 읽지 못했어요.");
                return;
            }

            if (header.MessageType != FaceLinkMessageType.Pong) // 임시: Pong은 2초마다라 제외
            {
                Log($"받음: {header.MessageType}, payload {payloadSize}바이트"); // 임시
            }

            // 신호 메시지 처리
            if (FaceLinkControlCodec.TryReadSignal(payload, in header))
            {
                switch (header.MessageType)
                {
                    case FaceLinkMessageType.Pong:
                        _pongCount++; // 2초마다 오므로 로그 대신 개수만 셈
                        break;
                    case FaceLinkMessageType.Bye:
                        Log("Bye 받음 → 의도적 종료라 재연결하지 않음. 연결을 닫아요.");
                        _tcp?.Close(); // 내가 닫아야 Host의 읽기가 끝나며 정리됨
                        break;
                    default:
                        Log($"예상하지 못한 신호: {header.MessageType}");
                        break;
                }
                return;
            }

            if (FaceLinkControlCodec.TryReadAccept(payload, in header, out var accept))
            {
                Log($"승인됨 (세션 키 {accept.SessionKey}, UDP 포트 {accept.DataPort})");
                StartSendingFrames(in accept);
                PingLoop(_tcp).Forget(); // 승인 뒤부터 Ping
            }
            else if (FaceLinkControlCodec.TryReadReject(payload, in header, out var reject))
            {
                Log($"거절됨: {reject.Reason}");
            }
            else
            {
                Log($"모르는 메시지: {header.MessageType}");
            }
        }

        // ───────── 프레임 보내기 ─────────

        private void StartSendingFrames(in FaceLinkAccept accept)
        {
            StopSendingFrames();

            if (_debugSource == null)
            {
                Log("_debugSource가 비어 있어요. 더미 오브젝트를 연결하세요.");
                return;
            }

            _sender = new UdpFaceFrameSender();
            if (_sender.Open(_host, accept.DataPort, accept.SessionKey) == false)
            {
                Log("UDP 송신을 열지 못했어요.");
                StopSendingFrames();
                return;
            }

            _frameSubscription = _debugSource.OnFrame.Subscribe(frame =>
            {
                if (_pauseFrames) return;
                _sender.Send(in frame);
            });
        }

        private void StopSendingFrames()
        {
            _frameSubscription?.Dispose();
            _frameSubscription = null;

            _sender?.Dispose();
            _sender = null;
        }

        // ───────── Ping ───────── (추가)

        /// <summary>승인 뒤 2초마다 Ping. 이 tcp가 닫히거나 다른 연결로 바뀌면 끝남</summary>
        private async UniTaskVoid PingLoop(TcpClient tcp) // 추가
        {
            // 읽기 루프의 buffer와 따로 써야 함: 읽기가 await 중인 버퍼에 쓰면 받은 데이터가 덮임
            // Ping 내용은 항상 같으니 한 번만 만들어 둠
            var pingBuffer = new byte[FaceLinkControlCodec.LengthPrefixSize + FaceLinkPacketHeader.Size];
            int length = FaceLinkControlCodec.WriteSignal(pingBuffer, FaceLinkMessageType.Ping);

            while (true)
            {
                await UniTask.Delay(PingIntervalMS, ignoreTimeScale: true);
                if (_tcp != tcp) return; // 끊겼거나 재접속됨

                if (_pausePing) continue;

                try
                {
                    tcp.GetStream().Write(pingBuffer, 0, length);
                }
                catch (IOException)
                {
                    return; // 연결 오류 → 정리는 읽기 루프의 finally가 함
                }
                catch (ObjectDisposedException)
                {
                    return; // 이미 닫힘
                }
                catch (InvalidOperationException)
                {
                    return; // 닫힌 TcpClient에 GetStream 호출
                }
            }
        }

        // ───────── 보조 ─────────

        /// <summary>
        /// count 바이트가 다 모일 때까지 읽는다. 다 모으기 전에 상대가 끊으면 false
        /// </summary>
        /// <remarks>
        /// TcpFaceLinkHost의 같은 이름 함수와 같은 내용 (임시 파일이라 복사해 둠)
        /// </remarks>
        private static async UniTask<bool> ReadExactly(NetworkStream stream, byte[] buffer, int count)
        {
            int received = 0;
            while (received < count)
            {
                int read = await stream.ReadAsync(buffer, received, count - received);
                if (read == 0) return false;

                received += read;
            }
            return true;
        }

        private void Log(string message)
        {
            Debug.Log($"[FaceLinkClient:{_deviceName}] {message}");
        }
    }
}