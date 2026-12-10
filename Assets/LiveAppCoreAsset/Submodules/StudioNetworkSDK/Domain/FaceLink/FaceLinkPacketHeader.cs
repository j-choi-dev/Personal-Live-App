using System;
using System.Buffers.Binary;

namespace StudioNetworkSDK.Domain
{
    /// <summary> FaceLink 메세지 종류</summary>
    /// <remarks>해당 enum값들은 전송 형식의 일부이므로 기존 값 변경x 끝에 추가만 할 것</remarks>
    public enum FaceLinkMessageType : byte
    {
        None = 0,
        Frame = 1, // face frame
        Hello = 2, // 승인 요청
        Accept = 3,// 승인
        Reject = 4,// 거절
        Bye = 5,   // 연결 종료
        Ping = 6,  // 연결 확인 요청
        Pong = 7,  // 연결 확인 응답
    }

    /// <summary> FaceLink 패킷 플래그 </summary>
    [Flags]
    public enum FaceLinkPacketFlags : ushort
    {
        None = 0,
        FaceTracking = 1 << 0, // 0번 bit 사용
    }

    /// <summary>FaceLink 공통 헤더 16바이트</summary>
    /// <remarks>UDP frame, TCP control message에서 모두 사용 가능</remarks>
    // 바이트 배치(리틀 엔디안 방식)
    // [0~3] magic - Magic 상수
    // [4] version
    // [5] message type
    // [6~7] flags
    // [8~11] session key
    // [12~15] sequence
    public readonly struct FaceLinkPacketHeader
    {
        /// <summary> 우리 앱 패킷 식별값 바이트 순서대로 'F', 'L', 'K', '1' </summary>
        public const uint Magic = 0x314B4C46;

        /// <summary> 현재 프로토콜 버젼. 형식이 바뀌면 올림 </summary>
        public const byte CurrentVersion = 1;
        public const int Size = 16;

        public readonly byte Version;
        public readonly FaceLinkMessageType MessageType;
        public readonly FaceLinkPacketFlags Flags;
        public readonly uint SessionKey;
        public readonly uint Sequence;

        private FaceLinkPacketHeader(
            byte version,
            FaceLinkMessageType messageType,
            FaceLinkPacketFlags flags,
            uint sessionKey,
            uint seq )
        {
            Version = version;
            MessageType = messageType;
            Flags = flags;
            SessionKey = sessionKey;
            Sequence = seq;
        }

        /// <summary>보낼 헤더 생성</summary>
        /// <remarks>버젼은 항상 현재 버젼</remarks>
        public static FaceLinkPacketHeader Create(FaceLinkMessageType messageType, FaceLinkPacketFlags flags,
            uint sessionKey, uint seq)
        {
            return new FaceLinkPacketHeader(CurrentVersion, messageType, flags, sessionKey, seq);
        }


        /// <summary> flag 일치 여부 확인 </summary>
        public bool HasFlag(FaceLinkPacketFlags flag) => (Flags & flag) == flag;

        /// <summary> dest 앞 16바이트에 header를 씀 </summary>
        public void Write(Span<byte> dest)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(dest.Slice(0, 4), Magic);
            dest[4] = Version;
            dest[5] = (byte)MessageType;
            BinaryPrimitives.WriteUInt16LittleEndian(dest.Slice(6, 2), (ushort)Flags);
            BinaryPrimitives.WriteUInt32LittleEndian(dest.Slice(8, 4), SessionKey);
            BinaryPrimitives.WriteUInt32LittleEndian(dest.Slice(12, 4), Sequence);
        }


        /// <summary> source 앞 16바이트에서 header를 읽음 </summary>
        /// <remarks>
        /// 길이, magic만 검사하고 버젼은 그대로 보냄
        /// </remarks>
        public static bool TryRead(ReadOnlySpan<byte> source, out FaceLinkPacketHeader header)
        {
            header = default;
            if (source.Length < Size) return false;
            if (BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(0, 4)) != Magic) return false;

            header = new FaceLinkPacketHeader(
                source[4],
                (FaceLinkMessageType)source[5],
                (FaceLinkPacketFlags)BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(6, 2)),
                BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(8, 4)),
                BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(12, 4)));
            return true;
        }
    }




}
