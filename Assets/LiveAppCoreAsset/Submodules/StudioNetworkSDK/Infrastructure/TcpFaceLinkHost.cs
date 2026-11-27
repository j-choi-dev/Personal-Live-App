using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.CompilerServices;
using StudioNetworkSDK.Domain;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// FaceLink 제어 연결 host(pc쪽, TCP)
    /// </summary>
    /// <remarks>
    /// 접속 대기, 메시지 읽기는 백그라운드, 이벤트 발행, 보내기, 닫기는 메인 스레드
    /// </remarks>
    public class TcpFaceLinkHost : MonoBehaviour, IFaceLinkControlSenderDomain, IFaceLinkControlReceiverDomain
    {
        /// <summary>최대 동시 연결 가능 수</summary>
        private const int MaxConnections = 4;

        private const int HelloTimeoutMS = 5000;
        private const int SendTimeoutMS = 1000;

        private Subject<FaceLinkControlEvent> _onEvent = new Subject<FaceLinkControlEvent>();
        public IObservable<FaceLinkControlEvent> OnEvent => _onEvent;

        public bool IsListening => _listener != null;

        //----------------------------only main thread
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private byte[] _sendBuffer = new byte[FaceLinkControlCodec.MaxMessageSize];
        //--------------------------------------------

        //-------------------------------------------thread 공유 자원(main, background)
        private object _lock = new object();
        private Queue<FaceLinkControlEvent> _pendingEvents = new Queue<FaceLinkControlEvent>();
        private Dictionary<int, Connection> _connections = new Dictionary<int, Connection>();
        private int _nextConnectionId = 1;
        //------------------------------------------------------------------------------

        /// <summary> 연결 하나에 대한 inner 클래스 </summary>
        private class Connection
        {
            public readonly int Id;
            public readonly TcpClient Client;
            public readonly NetworkStream Stream;

            public Connection(int id, TcpClient client)
            {
                Id = id;
                Client = client;
                Stream = client.GetStream();
            }

            public void Close()
            {
                Client.Close();
            }
        }


        //--------------------------------------------------------<Implement>
        public bool StartListening(int port)
        {
            if(IsListening)
            {
                Debug.LogWarning($"[TcpFaceLinkHost]이미 대기 중 상태. 먼저 StopListening 호출하세요");
                return false;
            }
            if(port < IPEndPoint.MinPort
            || port > IPEndPoint.MaxPort)
            {
                Debug.LogWarning($"[TcpFaceLinkHost] 잘못된 포트: {port}");
                return false;
            }

            var listener = new TcpListener(IPAddress.Any, port);

            try
            {
                listener.Start();
            }
            catch(SocketException e)
            {
                Debug.LogWarning($"[TcpFaceLinkHost] 포트 {port} 열기 실패 {e.SocketErrorCode}");
                return false;
            }

            _listener = listener;
            _cts = new CancellationTokenSource();
            AcceptLoop(listener, _cts.Token).Forget();
            return true;
        }

        public void StopListening()
        {
            if(IsListening == false)
            {
                return;
            }

            //취소
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;

            //대기 중단
            _listener.Stop();
            _listener = null;

            // 남은 연결과 발행 못한 이벤트 초기화
            List<Connection> connectionsToClose;
            lock(_lock)
            {
                connectionsToClose = new List<Connection>(_connections.Values);
                _connections.Clear();
                _pendingEvents.Clear();
            }

            // 닫는 동안 다른 스레드 붙잡지 않도록 close는 lock밖에서 
            foreach(var connection in connectionsToClose)
            {
                connection.Close();
            }
        }

        public void Send(int connectionId, in FaceLinkAccept accept)
        {
            int length = FaceLinkControlCodec.WriteAccept(_sendBuffer, in accept);
            WriteToConnection(connectionId, length);
        }

        public void Send(int connectionId, in FaceLinkReject reject)
        {
            int length = FaceLinkControlCodec.WriteReject(_sendBuffer, in reject);
            WriteToConnection(connectionId, length);

        }

        public void Disconnect(int connectionId)
        {
            //이미 보낸 데이터는 os 송신 버퍼에 있어서 disconnect해도 먼저 전송됨
            //끊김 이벤트는 read loop가 끝나면서 넣음
            FindConnection(connectionId)?.Close();
        }

        //--------------------------------------------------------</Implement>

        private void Update()
        {
            //tcp 메시지는 순서에 따라 처리해야 하므로 queue로 처리
            //발행 도중 stopslistening 불리면 남은 이벤트는 비워짐
            while(TryDequeueEvent(out var controlEvent))
            {
                _onEvent.OnNext(controlEvent);
            }
        }

        private void OnDisable()
        {
            StopListening();
        }

        /// <summary>대기큐에 controlEvent 추가  </summary>
        private void EnqueueEvent(FaceLinkControlEvent controlEvent, CancellationToken token)
        {
            lock(_lock)
            {
                if(token.IsCancellationRequested)
                {
                    return;
                }

                _pendingEvents.Enqueue(controlEvent);
            }
        }

        /// <summary>대기큐에서 controlEvent 추출  </summary>
        private bool TryDequeueEvent(out FaceLinkControlEvent controlEvent)
        {
            lock(_lock)
            {
                if(_pendingEvents.Count == 0)
                {
                    controlEvent = default;
                    return false;
                }

                controlEvent = _pendingEvents.Dequeue();
                return true;
            }
        }

        private async UniTaskVoid AcceptLoop(TcpListener listener, CancellationToken token)
        {
            await UniTask.SwitchToThreadPool();

            while(token.IsCancellationRequested == false)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync();
                }
                catch(Exception) when(token.IsCancellationRequested)
                {
                    break; //StopListening으로 리스너가 멈춤 -> 정상 종료
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    break;
                }

                Connection connection = TryAddConnection(client, token);
                if(connection == null)
                {
                    //정지 중이거나 연결이 너무 많으면 알리지 않고 close처리
                    client.Close();
                    continue;
                }

                ConnectionLoop(connection, token).Forget();
            }
        }

        /// <returns>list에 add했으면 연결, 받을 수 없으면 null</returns>
        private Connection TryAddConnection(TcpClient client, CancellationToken token)
        {
            lock(_lock)
            {
                if(token.IsCancellationRequested)
                {
                    return null;
                }
                if(_connections.Count >= MaxConnections)
                {
                    return null;
                }

                client.NoDelay = true; // 작은 byte의 응답은 모으지 않고 바로 보냄
                client.SendTimeout = SendTimeoutMS;

                var connection = new Connection(_nextConnectionId, client);
                _nextConnectionId++;
                _connections.Add(connection.Id, connection);
                return connection;
            }
        }

        /// <summary>Connection 반복처리</summary>
        private async UniTaskVoid ConnectionLoop(Connection connection, CancellationToken token)
        {
            var buffer = new byte[FaceLinkControlCodec.MaxPayloadSize];

            try
            {
                using (var helloTimeout = new CancellationTokenSource(HelloTimeoutMS)) //HelloTimeoutMS 뒤 스스로 취소되는 토큰으로 타임아웃 처리
                using (helloTimeout.Token.Register(connection.Close))                  //취소되면 Close 예약
                {
                    if(await ReadMessage(connection, buffer, token) == false)
                    {
                        return;
                    }
                }
                //using 벗어나면 둘 다 정리되면서 예약 취소됨

                // 이후 메시지는 시간 제한 없이 read. 끊김 감지를 위해 계속 read
                while(true)
                {
                    if(await ReadMessage(connection, buffer, token) == false)
                    {
                        return;
                    }
                }
            }
            catch(IOException)
            {
                //상대가 끊거나 연결 오류, 닫힌 연결 read 시도 -> 정상 종료
            }
            catch(ObjectDisposedException)
            {
                //close로 닫힌 뒤 read 시도 -> 정상 종료
            }
            catch(Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                // 어떤 예외로 끝나든 여기서만 정리하고 끊김을 정확히 한 번 알림
                RemoveConnection(connection);
                connection.Close();
                EnqueueEvent(FaceLinkControlEvent.CreateDisconnected(connection.Id), token);
            }
        }

        /// <summary>메시지 하나를 read해서 이벤트로 넣음</summary>
        /// <returns>읽을 수 없으면 false</returns>
        private async UniTask<bool> ReadMessage(Connection connection, byte[] buffer, CancellationToken token)
        {
            //길이 칸 2bytes read
            if(await ReadExactly(connection.Stream, buffer, FaceLinkControlCodec.LengthPrefixSize) == false)
            {
                return false;
            }
            if(FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize) == false)
            {
                return false;
            }
            // 헤더 + 본문 read. 크기는 이미 꺼냈으므로 덮어 씌워도 됨
            if (await ReadExactly(connection.Stream, buffer, payloadSize) == false)
            {
                return false;
            }

            EnqueueEvent(CreateMessageEvent(connection.Id, buffer, payloadSize), token);
            return true;
        }

        /// <summary> count 바이트만큼 read</summary>
        /// <returns>다 read 전 상대가 연결을 끊으면 false</returns>
        private async UniTask<bool> ReadExactly(NetworkStream stream, byte[] buffer, int count)
        {
            int received = 0;

            while(received < count)
            {
                int read = await stream.ReadAsync(buffer, received, count - received);
                if(read == 0)
                {   // 0 -> 상대가 연결을 끊은 상태
                    return false;
                }

                received += read;
            }
            return true;
        }

        /// <summary>받은 바이트를 이벤트로 변경</summary>
        /// <returns>해석 불가하면 InvalidMessage</returns>
        private FaceLinkControlEvent CreateMessageEvent(int connectionId, byte[] buffer, int payloadSIze)
        {
            var payload = new ReadOnlySpan<byte>(buffer, 0, payloadSIze);

            if(FaceLinkPacketHeader.TryRead(payload, out var header) 
            && FaceLinkControlCodec.TryReadHello(payload, in header, out var hello) )
            {
                return FaceLinkControlEvent.CreateHelloReceived(connectionId, header.Version, in hello);
            }

            return FaceLinkControlEvent.CreateInvalidMessage(connectionId);
        }

        private void RemoveConnection(Connection connection)
        {
            lock(_lock)
            {
                _connections.Remove(connection.Id);
            }
        }

        private Connection FindConnection(int connectionId)
        {
            lock(_lock)
            {
                _connections.TryGetValue(connectionId, out var connection);
                return connection;
            }
        }

        /// <summary>_sendbuffer 앞 lenth바이트를 보냄</summary>
        /// <remarks>실패 시 연결을 닫음->끊김 이벤트로 드러남</remarks>
        private void WriteToConnection(int connectionId, int length)
        {
            Connection connection = FindConnection(connectionId);
            if(connection == null)
            {
                return; //이미 끊긴 연결
            }

            try
            {
                connection.Stream.Write(_sendBuffer, 0, length);
            }
            catch(IOException e)
            {
                Debug.LogWarning($"[TcpFaceLinkHost]연결 {connectionId}에 보내지 못했습니다. : {e.Message}");
                connection.Close();
            }
            catch(ObjectDisposedException)
            {
                //보내는 사이에 닫힘 -> 끊김 이벤트가 곧 옮
            }
        }



    }
}
