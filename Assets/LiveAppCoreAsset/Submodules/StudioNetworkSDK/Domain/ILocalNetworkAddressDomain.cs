using System.Collections.Generic;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// 해당 PC의 LAN 주소 조회 
    /// </summary>
    public interface ILocalNetworkAddressDomain
    {
        /// <summary>
        /// 다른 기기가 접속할 수 있을 법한 IPv4 주소 후보 중 우선순위 높은 것부터 get
        /// </summary>
        /// <returns>접속할 만한 ipv4주소가 없으면 false</returns>
        IReadOnlyList<string> GetLocalAddresses();
    }
}
