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
    public class TcpFaceLinkHost : MonoBehaviour, IFaceLinkHostSenderDomain, IFaceLinkHostReceiverDomain
    {
        /// <summary>최대 동시 연결 가능 수</summary>
        private const int MaxConnections = 4;

        private const int HelloTimeoutMS = 5000;
        private const int SendTimeoutMS = 1000;
        private const int IdleTimeoutMS = 5000;

        private Subject<FaceLinkHostEvent> _onEvent = new Subject<FaceLinkHostEvent>();
        public IObservable<FaceLinkHostEvent> OnEvent => _onEvent;

        public bool IsListening => _listener != null;

        //----------------------------only main thread
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private byte[] _sendBuffer = new byte[FaceLinkControlCodec.MaxMessageSize];
        //--------------------------------------------

        //-------------------------------------------thread 공유 자원(main, background)
        private object _lock = new object();
        private Queue<FaceLinkHostEvent> _pendingEvents = new Queue<FaceLinkHostEvent>();
        private Queue<int> _pendingPongs = new Queue<int>(); //pong 보낼 연결 id
        private Dictionary<int, Connection> _connections = new Dictionary<int, Connection>();
        private int _nextConnectionId = 1;
        //------------------------------------------------------------------------------

        /// <summary> 연결 하나에 대한 inner 클래스 </summary>
        private class Connection
        {
            public readonly int Id;
            public readonly TcpClient Client;
            public readonly NetworkStream Stream;
            /// <summary>Bye 보내고 송신을 닫았는지 체크</summary>
            public bool IsSendClosed{ get; private set; }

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

            /// <summary>
            /// 송신만 닫고(FIN) 읽기는 유지해서 상대가 닫는 것을 감지함
            /// </summary>
            public void ShutdownSend()
            {
                IsSendClosed = true;

                try
                {
                    Client.Client.Shutdown(SocketShutdown.Send);
                }
                catch (SocketException) { }         //이미 끊긴 연결
                catch (ObjectDisposedException) { } //이미 닫힌 연결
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
                _pendingPongs.Clear();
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

        /// <remarks>
        /// 바로 Close하지 않는 이유는 아직 안 읽은 수신 데이터가 있을 때 Close하면 RST가 나가서 상대가 Bye를 못 읽을 수 있음
        /// </remarks>
        public void SendBye(int connectionId)
        {
            Connection connection = FindConnection(connectionId);
            if (connection == null
            || connection.IsSendClosed)
            {
                return;
            }

            int length = FaceLinkControlCodec.WriteSignal(_sendBuffer, FaceLinkMessageType.Bye);
            WriteToConnection(connectionId, length);
            connection.ShutdownSend();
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

            //ping 응답 위와 같은 이유로 queue로 처리
            while(TryDequeuePong(out int connectionId))
            {
                int length = FaceLinkControlCodec.WriteSignal(_sendBuffer, FaceLinkMessageType.Pong);
                WriteToConnection(connectionId, length);
            }
        }

        private void OnDisable()
        {
            StopListening();
        }

        /// <summary>대기큐에 controlEvent 추가  </summary>
        private void EnqueueEvent(FaceLinkHostEvent controlEvent, CancellationToken token)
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
        private bool TryDequeueEvent(out FaceLinkHostEvent controlEvent)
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
        
        /// <summary>Pong 보낼 연결 id 추가</summary>
        private void EnqueuePong(int connectionId, CancellationToken token)
        {
            lock(_lock)
            {
                if(token.IsCancellationRequested)
                {
                    return;
                }

                _pendingPongs.Enqueue(connectionId);
            }
        }

        /// <summary>Pong 보낼 연결 id 추출</summary>
        private bool TryDequeuePong(out int connectionId)
        {
            lock(_lock)
            {
                if(_pendingPongs.Count == 0)
                {
                    connectionId = default;
                    return false;
                }

                connectionId = _pendingPongs.Dequeue();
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
                //모든 메시지에 시간제한을 걺
                //첫 메시지는 HelloTimeoutMS 이후는 IdleTimeoutMS
                bool isFirstMessage = true;

                while(true)
                {
                    int timeoutMS = HelloTimeoutMS;
                    bool allowPing = false;
                    //첫 메시지가 Ping이면 허락 안 함 -> hello 없이 Ping만 보내는 연결이 무한 유지될 수 있기 때문
                    if (isFirstMessage == false)
                    {
                        timeoutMS = IdleTimeoutMS;
                        allowPing = true;
                    }

                    using (var timeout = new CancellationTokenSource(timeoutMS)) //timeoutMS 뒤 스스로 취소되는 토큰
                    using (timeout.Token.Register(connection.Close))             //취소되면 close예약
                    {
                        if(await ReadMessage(connection, buffer, allowPing, token) == false)
                        {
                            Debug.Log($"[TcpFaceLinkHost] 연결 {connection.Id} 읽기 종료: 상대가 닫음(0바이트)"); 
                            return;
                        }
                    }

                    isFirstMessage = false;
                }
            }
            catch(IOException e)
            {
                //상대가 끊거나 연결 오류, 닫힌 연결 read 시도 -> 정상 종료
                Debug.Log($"[TcpFaceLinkHost] 연결 {connection.Id} 읽기 종료: IOException {e.Message}"); 
            }
            catch(ObjectDisposedException)
            {
                //close로 닫힌 뒤 read 시도 -> 정상 종료
                Debug.Log($"[TcpFaceLinkHost] 연결 {connection.Id} 읽기 종료: ObjectDisposedException"); 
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
                EnqueueEvent(FaceLinkHostEvent.CreateDisconnected(connection.Id), token);
            }
        }

        /// <summary>메시지 하나를 read해서 이벤트로 넣음</summary>
        /// <param name="allowPing">false면 Ping도 일반 메시지로 처리 → InvalidMessage</param> 
        /// <returns>읽을 수 없으면 false</returns>
        private async UniTask<bool> ReadMessage(Connection connection, byte[] buffer, bool allowPing, CancellationToken token)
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
            //Ping은 이벤트로 발행하지 않고 여기서 Pong 예약
            if(allowPing && IsPing(buffer, payloadSize))
            {
                EnqueuePong(connection.Id, token);
                return true;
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
        private FaceLinkHostEvent CreateMessageEvent(int connectionId, byte[] buffer, int payloadSIze)
        {
            var payload = new ReadOnlySpan<byte>(buffer, 0, payloadSIze);

            if(FaceLinkPacketHeader.TryRead(payload, out var header) 
            && FaceLinkControlCodec.TryReadHello(payload, in header, out var hello) )
            {
                return FaceLinkHostEvent.CreateHelloReceived(connectionId, header.Version, in hello);
            }

            return FaceLinkHostEvent.CreateInvalidMessage(connectionId);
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
            if(connection == null
            || connection.IsSendClosed )
            {
                return; //이미 끊긴 연결이거나 Bye 이후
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

        /// <summary>형식에 맞는 Ping인지 판단</summary>
        private bool IsPing(byte[] buffer, int payloadSize)
        {
            var payload = new ReadOnlySpan<byte>(buffer, 0, payloadSize);

            return FaceLinkPacketHeader.TryRead(payload, out var header)
                && header.MessageType == FaceLinkMessageType.Ping
                && FaceLinkControlCodec.TryReadSignal(payload, in header);
        }

    }
}
