using Cysharp.Threading.Tasks;
using StudioNetworkSDK.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using UniRx;
using UnityEngine;


namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// FaceLink TCP로 제어처리 관련 연결 client(iPhone쪽)    pair <see cref="TcpFaceLinkHost"/>
    /// </summary>
    public class TcpFaceLinkClient : 
        IFaceLinkClientReceiverDomain, IFaceLinkClientSenderDomain, IDisposable
    {
        /// <summary>주소 하나 당 연결 시도 제한시간</summary>
        private const int ConnectTimeoutMS = 3000;
        /// <summary>Ping 간격</summary>
        private const int PingIntervalMS = 2000;
        private const int SendTimoutMS = 1000;
        /// <summary>이 시간 동안 아무것도 못 받으면 끊김 판정</summary>
        private const float SilenceLimitSec = 5.0f;

        private Subject<FaceLinkClientEvent> _onEvent = new Subject<FaceLinkClientEvent>();
        public IObservable<FaceLinkClientEvent> OnEvent => _onEvent;

        public bool IsConnected => _isConnected;

        /// <summary>시도 중 or 연결된 tcp 소켓</summary>
        private TcpClient _client; 
        /// <summary>시도 중 or 연결 중</summary>
        private bool _isRunning;
        /// <summary>TCP 연결 완</summary>
        private bool _isConnected;
        /// <summary>승인됨 -> Ping 송신</summary>
        private bool _isAccepted;
        /// <summary>옛 작업 식별용으로 시작 or 끝날 때마다 증가</summary>
        private int _generation;
        /// <summary>마지막으로 수신받은 시간</summary>
        private float _lastReceiveTime;
        private byte[] _sendbuffer = new byte[FaceLinkControlCodec.MaxMessageSize];



        //--------------------------------------------------------------------<implements>
        public bool Connect(IReadOnlyList<string> hosts, int port)
        {
            if(_isRunning)
            {
                Debug.LogWarning("[TcpFaceLinkClient]이미 연결 중이거나 시도 중입니다. 먼저 Disconnect호출하세요.");
                return false;
            }
            if(hosts == null 
            || hosts.Count == 0)
            {
                Debug.LogWarning("[TcpFaceLinkClient]연결할 주소가 없습니다.");
                return false;
            }
            if(port < IPEndPoint.MinPort
            || port > IPEndPoint.MaxPort)
            {
                Debug.LogWarning($"[TcpFaceLinkClient]잘못된 포트입니다. port : {port}");
                return false;
            }

            _generation++;
            _isRunning = false;
            ConnectLoop(new List<string>(hosts), port, _generation).Forget(); //시도 도중에 바깥에서 목록이 바껴도 영향 없도록 복사

            return true;
        }

        public void Send(in FaceLinkHello hello)
        {
            if(_isConnected == false)
            {
                Debug.LogWarning("[TcpFaceLinkClient] 연결되지 않아 Hello를 보낼 수 없습니다");
                return;
            }

            int len = FaceLinkControlCodec.WriteHello(_sendbuffer, in hello);
            Write(len);
        }

        public void Disconnect()
        {
            CloseAndReset(); //직접 끊은 것이므로 OnNext 안 함
        }

        public void Dispose()
        {
            CloseAndReset();
            _onEvent.Dispose();
        }
        //--------------------------------------------------------------------</implements>


        private async UniTaskVoid ConnectLoop(List<string>hosts, int port, int generation)
        {
            foreach(string host in hosts)
            {
                var tcp = new TcpClient { NoDelay = true, SendTimeout = SendTimoutMS };
                _client = tcp;

                bool connected = await TryConnect(tcp, host, port);
                if(generation != _generation)
                {
                    tcp.Close();
                    return; //시도 도중 disconnect됨 -> 이벤트 없음
                }

                if(connected)
                {
                    _isConnected = true;
                    _lastReceiveTime = Time.realtimeSinceStartup;
                    ReadLoop(tcp, generation).Forget();
                    KeepAliveLoop(generation).Forget();
                    _onEvent.OnNext(FaceLinkClientEvent.CreateConnected(host));
                    return;
                }

                tcp.Close();
            }//foreach

            //상태를 먼저 비워야 받는 쪽이 이벤트 안에서 바로 Connect를 다시 부를 수 있음
            CloseAndReset();
            _onEvent.OnNext(FaceLinkClientEvent.CreateConnectFailed());
        }

        /// <summary>주소 하나를 제한 시간 안에 연결 시도</summary>
        /// <remarks>
        /// iOS에선 연결 도중 Close 해도 ConnectAsync가 끝나지 않을 수 있음
        /// 그래서 Close로 끊기를 기다리지 않고 시도와 제한 시간 중 먼저 끝나는 쪽을 따르도록 수정
        /// </remarks>
        /// <returns>연결 성공 시 true</returns>
        private async UniTask<bool> TryConnect(TcpClient tcp, string host, int port)
        {
            float startTime = Time.realtimeSinceStartup; // 임시 테스트 중
            Debug.Log($"[TcpFaceLinkClient]연결 시도 시작 : {host}"); //임시 테스트 중

            Task connectTask = tcp.ConnectAsync(host, port);
            Task finished = await Task.WhenAny(connectTask, Task.Delay(ConnectTimeoutMS));

            if(finished != connectTask)
            {
                Debug.Log($"[TcpFaceLinkClient] 연결 시간 초과: {host} ({Time.realtimeSinceStartup - startTime:F1}초)"); // 임시 테스트용
                tcp.Close();
                //남겨진 시도가 나중에 예외로 끝나도 처리 안 된 예외warning이 뜨지 않도록 받아 둠
                //_ = 일부러 기다리지 않음 -> 끝나지 않는 시도에 다시 묶이지 않도록 
                _ = connectTask.ContinueWith(task => { _ = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return false;
            }
            
            try
            {   
                //이미 끝난 시도. 실패했다면 여기서 예외로 나옴
                await connectTask;
                Debug.Log($"[TcpFaceLinkClient] 연결 성공: {host} ({Time.realtimeSinceStartup - startTime:F1}초)"); // 임시 테스트용
                return true;
            }
            catch(SocketException e)
            {
                Debug.Log($"[TcpFaceLinkClient] 연결 실패: {host} {e.SocketErrorCode} ({Time.realtimeSinceStartup - startTime:F1}초)"); // 임시 테스트용
                return false; //거부되거나 도달 불가 시
            }
            catch(ObjectDisposedException)
            {
                return false; //Disconnect로 닫힐 시
            }
            catch(Exception e)
            {
                //연결 도중 닫으면 플랫폼에 따라 다른 예외가 날 수 있음
                Debug.LogWarning($"[TcpFaceLinkClient]{host} 연결 실패 : {e.GetType().Name} {e.Message}");
                return false;
            }
            
        }

        /// <summary>메시지를 반복해서 read</summary>
        /// <remarks>상대가 끊거나 오류면 Disconnected</remarks>
        private async UniTaskVoid ReadLoop(TcpClient tcp, int generation)
        {
            //연결마다 따로 생성 -> 옛 연결의 read와 버퍼가 공유되지 않기 위함
            var buffer = new byte[FaceLinkControlCodec.MaxPayloadSize];

            try
            {
                NetworkStream stream = tcp.GetStream();
                while (true)
                {
                    if (await ReadExactly(stream, buffer, FaceLinkControlCodec.LengthPrefixSize) == false)
                    {
                        break; //상대가 닫음
                    }
                    if(FaceLinkControlCodec.TryReadPayloadSize(buffer, out int payloadSize) == false)
                    {
                        break; //길이 칸 이상
                    }
                    if(await ReadExactly(stream, buffer, payloadSize) == false)
                    {
                        break;
                    }
                    if(generation != _generation)
                    {
                        return; //read 중에 끝남
                    }

                    _lastReceiveTime = Time.realtimeSinceStartup;
                    if(HandleMessage(buffer, payloadSize) == false)
                    {
                        break;
                    }
                }//while
            }//try
            catch(IOException)
            {
                //상대가 끊거나 연결 오류
            }
            catch(ObjectDisposedException)
            {
                //닫힌 소켓 read 시도
            }
            catch(InvalidOperationException)
            {
                //닫힌 TcpClient에 GetStream호출 시
            }

            if(generation != _generation)
            {
                return; //직접 닫았거나 Rejected or Bye를 이미 낸 경우
            }

            CloseAndReset();
            _onEvent.OnNext(FaceLinkClientEvent.CreateDisconnected());
        }

        /// <summary>2초마다 무응답 체크. 승인 뒤에는 Ping 송신</summary>
        private async UniTaskVoid KeepAliveLoop(int generation)
        {
            while(true)
            {
                await UniTask.Delay(PingIntervalMS, ignoreTimeScale: true);
                if(generation != _generation)
                {
                    return;
                }

                //앱이 백그라운드에서 돌아온 경우도 시간이 크게 건너뛰어 여기서 끊김 처리됨
                if(Time.realtimeSinceStartup - _lastReceiveTime > SilenceLimitSec)
                {
                    CloseAndReset();
                    _onEvent.OnNext(FaceLinkClientEvent.CreateDisconnected());
                    return;
                }

                //host는 첫 메시지 Ping을 거부하므로 승인 뒤부터 보냄
                if(_isAccepted)
                {
                    int len = FaceLinkControlCodec.WriteSignal(_sendbuffer, FaceLinkMessageType.Ping);
                    Write(len);
                }
            }
        }

        /// <summary>받은 메시지 하나 처리</summary>
        /// <returns>계속 읽으면 true. 마지막 이벤트 or 해석 불가면 false</returns>
        private bool HandleMessage(byte[] buffer, int payloadSize)
        {
            var payload = new ReadOnlySpan<byte>(buffer, 0, payloadSize);
            if(FaceLinkPacketHeader.TryRead(payload, out var header) == false)
            {
                return false;
            }

            if(FaceLinkControlCodec.TryReadSignal(payload, in header))
            {
                switch (header.MessageType)
                {
                    case FaceLinkMessageType.Pong: 
                        return true;
                    case FaceLinkMessageType.Bye:
                        CloseAndReset();        //직접 끊어야 host의 read가 끝나며 정리됨
                        _onEvent.OnNext(FaceLinkClientEvent.CreateBye());
                        return false;
                    default:
                        return false;           //client가 받을 일 없는 신호 (Ping) -> 해석 불가
                }//switch
            }//if

            if(FaceLinkControlCodec.TryReadAccept(payload, in header, out var accept))
            {
                _isAccepted = true;
                _onEvent.OnNext(FaceLinkClientEvent.CreateAccepted(in accept));
                return true;
            }

            if(FaceLinkControlCodec.TryReadReject(payload, in header, out var reject))
            {
                CloseAndReset();
                _onEvent.OnNext(FaceLinkClientEvent.CreateRejected(reject.Reason));
                return false;
            }

            return false;
        }

        /// <summary>count만큼의 바이트 read</summary>
        /// <returns>다 read 전에 상대가 연결을 끊으면 false</returns>
        private async UniTask<bool> ReadExactly(NetworkStream stream, byte[] buffer, int count)
        {
            int received = 0;

            while(received < count)
            {
                int read = await stream.ReadAsync(buffer, received, count - received);
                // read == 0 -> 상대가 연결을 끊은 상태
                if(read == 0) 
                {
                    return false;
                }

                received += read;
            }
            return true;
        }

        private void Write(int length)
        {
            if(_isConnected == false)
            {
                return;
            }

            try
            {
                _client.GetStream().Write(_sendbuffer, 0, length);
            }
            catch(IOException e)
            {
                Debug.LogWarning($"[TcpFaceLinkClient] Write 실패 : {e.Message}");
                _client.Close();
            }
            catch(ObjectDisposedException)
            {
                //이미 닫힘 -> 읽기 루프가 정리
            }
            catch(InvalidOperationException)
            {
                //닫힌 TcpClient에 GetStream 호출
            }
        }
        
        /// <summary>현재 시도와 연결을 끝내고 상태 초기화</summary>
        /// <remarks>generation을 넘기므로 진행 중인 작업은 await에서 돌아온 뒤 이벤트 없이 끝남</remarks>
        private void CloseAndReset()
        {
            _generation++;
            _client?.Close();
            _client = null;
            _isRunning = false;
            _isConnected = false;
            _isAccepted = false;
        }
    }
}
