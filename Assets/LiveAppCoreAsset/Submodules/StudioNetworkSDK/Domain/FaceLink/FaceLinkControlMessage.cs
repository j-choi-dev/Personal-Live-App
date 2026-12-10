using System;

namespace StudioNetworkSDK.Domain
{

    /// <summary> 연결 거절 사유 </summary>
    public enum  FaceLinkRejectReason : byte
    {
        None = 0,
        WrongCode = 1,       //연결 코드 틀림
        TooManyAttempts = 2, //횟수 초과로 연결 코드가 바뀜
        Busy = 3,            //이미 다른 기기와 연결 중
        VersionMismatch = 4, //프로토콜 버전이 다름
        InvalidMessage = 5,  //형식이 잘못된 메시지
    }

    /// <summary>
    /// 연결 요청 (iphone -> pc) 접속 후 가장 먼저 보내는 메시지
    /// </summary>
    public readonly struct FaceLinkHello
    {
        /// <summary> 기기 이름 최대 글자 수 </summary>
        public const int MaxDeviceNameLength = 16;

        /// <summary> 기기 이름 최대 바이트 수 (utf-8기준 char하나는 최대 3바이트)</summary>
        public const int MaxDeviceNameBytes = MaxDeviceNameLength * 3;

        /// <summary> 연결 코드 </summary>
        public readonly uint Code;

        /// <summary> 기기 고유 id </summary>
        public readonly Guid DeviceId;

        /// <summary> 기기 이름 </summary>
        public readonly string DeviceName;

        public FaceLinkHello(uint code, Guid deviceId, string deviceName)
        {
            Code = code;
            DeviceId = deviceId;
            string name = deviceName ?? string.Empty;
            DeviceName = name.Length > MaxDeviceNameLength
                ? name.Substring(0, MaxDeviceNameLength) 
                : name;
        }

    }


    /// <summary> 연결 승인 (pc -> iphone) </summary>
    public readonly struct FaceLinkAccept
    {
        /// <summary>이후 udp 프레임마다 실을 세션 키 </summary>
        public readonly uint SessionKey;

        /// <summary>프레임을 보낼 udp 포트 </summary>
        public readonly ushort DataPort;

        public FaceLinkAccept(uint sessionKey, ushort dataPort)
        {
            SessionKey = sessionKey;
            DataPort = dataPort;
        }
    }

    /// <summary>연결 거절 (pc -> iphone). 보낸 뒤 pc가 연결을 닫음 </summary>
    public readonly struct FaceLinkReject
    {
        public readonly FaceLinkRejectReason Reason;

        public FaceLinkReject(FaceLinkRejectReason reason)
        {
            Reason = reason;
        }
    
    }

}