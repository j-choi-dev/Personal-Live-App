using System;
using System.Buffers.Binary;
using System.Text;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// FaceLink control message  (TCP) 바이트 변환
    /// </summary>
    /// <remarks>
    /// 메시지 = 길이(2) + 헤더(16) + 본문
    /// 형식만 검사하고 신호 메시지(Bye,Ping,Pong)는 본문 없이 헤더만 보냄
    /// </remarks>
    public static class FaceLinkControlCodec
    {
        public const int LengthPrefixSize = 2;
        public const int MaxPayloadSize = 1024;

        /// <summary> 쓰기 버퍼에 필요한 최대 크기 </summary>
        public const int MaxMessageSize = LengthPrefixSize + MaxPayloadSize;

        private const int HelloFixedSize = 4 + 16 + 1; 
        private const int AcceptBodySize = 4 + 2;
        private const int RejectBodySize = 1;
        private const int SignalBodySize = 0;

        /// <returns>버퍼에 쓴 전체 바이트 수(길이 칸 포함)</returns>
        public static int WriteHello(Span<byte> buffer, in FaceLinkHello hello)
        {
            byte[] name = Encoding.UTF8.GetBytes(hello.DeviceName ?? string.Empty);
            int bodySize = HelloFixedSize + name.Length;
            Span<byte> body = BeginMessage(buffer, FaceLinkMessageType.Hello, bodySize);

            BinaryPrimitives.WriteUInt32LittleEndian(body.Slice(0, 4), hello.Code);
            hello.DeviceId.TryWriteBytes(body.Slice(4, 16) );
            body[20] = (byte)name.Length;
            name.AsSpan().CopyTo(body.Slice(21));

            return GetMessageSize(bodySize);
        }

        /// <returns>버퍼에 쓴 전체 바이트 수(길이 칸 포함)</returns>
        public static int WriteAccept(Span<byte> buffer, in FaceLinkAccept accept)
        {
            Span<byte> body = BeginMessage(buffer, FaceLinkMessageType.Accept, AcceptBodySize);

            BinaryPrimitives.WriteUInt32LittleEndian(body.Slice(0, 4), accept.SessionKey);
            BinaryPrimitives.WriteUInt16LittleEndian(body.Slice(4, 2), accept.DataPort);

            return GetMessageSize(AcceptBodySize);
        }

        /// <returns>버퍼에 쓴 전체 바이트 수 (길이 칸 포함)</returns>
        public static int WriteReject(Span<byte> buffer, in FaceLinkReject reject)
        {
            Span<byte> body = BeginMessage(buffer, FaceLinkMessageType.Reject, RejectBodySize);
            body[0] = (byte)reject.Reason;

            return GetMessageSize(RejectBodySize);
        }

        /// <summary>신호 메시지(Bye,Ping,Pong) write</summary>
        /// /// <returns>버퍼에 쓴 전체 바이트 수 (길이 칸 포함)</returns>
        public static int WriteSignal(Span<byte> buffer, FaceLinkMessageType type)
        {
            if (IsSignal(type) == false)
            {
                throw new ArgumentException($"[FaceLinkControlCodec]{type}은 신호 메시지가 아닙니다.", nameof(type));
            }

            BeginMessage(buffer, type, SignalBodySize);
            return GetMessageSize(SignalBodySize);
        }

        /// <summary>
        /// 길이 칸 2바이트를 읽고 뒤 payload(헤더 + 본문)크기를 get
        /// </summary>
        public static bool TryReadPayloadSize(ReadOnlySpan<byte> prefix, out int payloadSize)
        {
            payloadSize = 0;
            if(prefix.Length < LengthPrefixSize)
            {
                return false;
            }

            int size = BinaryPrimitives.ReadUInt16LittleEndian(prefix);
            if(size < FaceLinkPacketHeader.Size 
            || size > MaxPayloadSize )
            {
                return false;
            }

            payloadSize = size;
            return true;
        }

        /// <param name="payload">헤더 + 본문(길이 칸 제외)</param>
        /// <param name="header">FaceLinkPacketHeader.TryRead로 payload에서 먼저 읽은 헤더</param>
        public static bool TryReadHello(ReadOnlySpan<byte> payload, in FaceLinkPacketHeader header, out FaceLinkHello hello)
        {
            hello = default;
            if(TryGetBody(payload, in header, FaceLinkMessageType.Hello, out ReadOnlySpan<byte> body) == false)
            {
                return false;
            }
            if(body.Length < HelloFixedSize)
            {
                return false;
            }

            int nameByteCount = body[20];
            if(nameByteCount > FaceLinkHello.MaxDeviceNameBytes)
            {
                return false;
            }
            if(body.Length != HelloFixedSize + nameByteCount)
            {
                return false;
            }

            uint code = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(0, 4));
            var deviceId = new Guid(body.Slice(4, 16));
            string deviceName = Encoding.UTF8.GetString(body.Slice(21, nameByteCount));

            hello = new FaceLinkHello(code, deviceId, deviceName);
            return true;
        }

        /// <param name="payload">헤더 + 본문 (길이 칸 제외)</param>
        /// <param name="header">FaceLinkPacketHeader.TryRead로 payload에서 먼저 읽은 헤더</param>
        public static bool TryReadAccept(ReadOnlySpan<byte> payload, in FaceLinkPacketHeader header, out FaceLinkAccept accept)
        {
            accept = default;
            if(TryGetBody(payload, in header, FaceLinkMessageType.Accept, out ReadOnlySpan<byte> body) == false)
            {
                return false;
            }
            if(body.Length != AcceptBodySize)
            {
                return false;
            }

            uint sessionKey = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(0, 4));
            ushort dataPort = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(4, 2));

            accept = new FaceLinkAccept(sessionKey, dataPort);
            return true;
        }

        /// <param name="payload">헤더 + 본문 (길이 칸 제외)</param>
        /// <param name="header">FaceLinkPacketHeader.TryRead로 payload에서 먼저 읽은 헤더</param>
        public static bool TryReadReject(ReadOnlySpan<byte> payload, in FaceLinkPacketHeader header, out FaceLinkReject reject)
        {
            reject = default;
            if(TryGetBody(payload, in header, FaceLinkMessageType.Reject, out ReadOnlySpan<byte> body) == false)
            {
                return false;
            }
            if(body.Length != RejectBodySize)
            {
                return false;
            }

            reject = new FaceLinkReject((FaceLinkRejectReason)body[0]);
            return true;
        }

        /// <summary>신호 메시지(Bye,Ping,Pong) 형식 검사 </summary>
        /// <param name="payload">헤더 + 본문 (길이 칸 제외)</param>
        /// <param name="header">FaceLinkPacketHeader.TryRead로 payload에서 먼저 읽은 헤더</param>
        public static bool TryReadSignal(ReadOnlySpan<byte> payload, in FaceLinkPacketHeader header)
        {
            if(IsSignal(header.MessageType) == false)
            {
                return false;
            }
            if(TryGetBody(payload, in header, header.MessageType, out ReadOnlySpan<byte> body) == false)
            {
                return false;
            }

            return body.Length == SignalBodySize;
        }

        /// <summary>본문 없는 신호 메시지인지 판별</summary>
        public static bool IsSignal(FaceLinkMessageType type)
        {
            return type == FaceLinkMessageType.Bye
                || type == FaceLinkMessageType.Ping
                || type == FaceLinkMessageType.Pong;
        }

    

        /// <summary>
        /// 길이 칸과 헤더를 쓰고 본문을 쓸 영역을 반환
        /// </summary>
        private static Span<byte> BeginMessage(Span<byte> buffer, FaceLinkMessageType type, int bodySize)
        {
            int payloadSize = FaceLinkPacketHeader.Size + bodySize;
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(0, LengthPrefixSize), (ushort)payloadSize);

            var header = FaceLinkPacketHeader.Create(type, FaceLinkPacketFlags.None, FaceLinkSessionKey.None, 0);
            header.Write(buffer.Slice(LengthPrefixSize, FaceLinkPacketHeader.Size));

            return buffer.Slice(LengthPrefixSize + FaceLinkPacketHeader.Size, bodySize);
        }

        private static int GetMessageSize(int bodySize)
        {
            return LengthPrefixSize + FaceLinkPacketHeader.Size + bodySize;
        }

        private static bool TryGetBody(ReadOnlySpan<byte> payload, in FaceLinkPacketHeader header,
            FaceLinkMessageType expectedType, out ReadOnlySpan<byte> body)
        {
            body = default;
            if(header.MessageType != expectedType)
            {
                return false;
            }
            if(payload.Length < FaceLinkPacketHeader.Size)
            {
                return false;
            }

            body = payload.Slice(FaceLinkPacketHeader.Size);
            return true;
        }

    }
}
