using System;

namespace StudioNetworkSDK.Domain
{
    /// <summary> FaceLink 메세지 종류</summary>
    /// <remarks>해당 enum값들은 전송 형식의 일부이므로 기존 값 변경x 끝에 추가만 할 것</remarks>
    public enum FaceLinkMessageType : byte
    {
        None = 0,
        Frame = 1, //face frame
        Hello = 2, // 승인 요청
        Accept = 3,// 승인
        Reject = 4,// 거절
        Bye = 5,   //연결 종료
    }

    /// <summary> FaceLink 패킷 플래그 </summary>
    [Flags]
    public enum FaceLinkPacketFlags : ushort
    {
        None = 0,
        FaceTracking = 1 << 0, // 0번 bit 사용
    }

    /// <summary>FaceLink 패킷 헤더</summary>
    // 바이트 배치(리틀 엔디안 방식)
    // [0~3] magic - Magic 상수, 전송되지만 필드로 들고 있지 않음.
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

        public FaceLinkPacketHeader(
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

        /// <summary>현재 버젼 헤더 생성</summary>
        /// <remarks> 보내는 쪽에서 사용</remarks>
        public static FaceLinkPacketHeader Create(FaceLinkMessageType messageType, FaceLinkPacketFlags flags,
            uint sessionKey, uint seq)
        {
            return new FaceLinkPacketHeader(CurrentVersion, messageType, flags, sessionKey, seq);
        }

        public bool HasFlag(FaceLinkPacketFlags flag)
        {
            return (Flags & flag) == flag;
        }
    
    }




}
