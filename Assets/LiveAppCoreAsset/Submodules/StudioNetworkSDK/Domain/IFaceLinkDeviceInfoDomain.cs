using System;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// Hello에 담을 기기 정보
    /// </summary>
    public interface IFaceLinkDeviceInfoDomain
    {
        /// <summary>기기 고유 번호</summary>
        Guid DeviceId { get; }
        /// <summary>화면에 띄울 기기 이름</summary>
        string DeviceName { get; }
    }
}
