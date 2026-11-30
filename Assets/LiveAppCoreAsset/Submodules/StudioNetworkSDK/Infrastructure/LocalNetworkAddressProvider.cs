using StudioNetworkSDK.Domain;
using System.Net;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Net.Sockets;


namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// 네트워크 어댑터 목록에서 LAN IPv4 주소 후보를 고르는 클래스
    /// </summary>
    /// <remarks>
    /// 기본 gateway가 있는 adapter의 주소를 앞에 둚(가상 adapter는 보통 gateway가 없다고 함)
    /// </remarks>
    public class LocalNetworkAddressProvider : ILocalNetworkAddressDomain
    {

        public IReadOnlyList<string> GetLocalAddresses()
        {
            var withGateway = new List<string>();
            var withoutGateway = new List<string>();

            NetworkInterface[] adapters;

            try
            {
                //cmd 창에 ipconfig 입력 시 나오는 adapter목록을 코드를 얻을 수 있음
                adapters = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch(NetworkInformationException e)
            {
                UnityEngine.Debug.LogWarning($"[LocalNetworkAddressProvider]네트워크 어댑터 읽기 실패. {e.Message}");
                return withGateway;
            }

            foreach(NetworkInterface adapter in adapters)
            {
                if(adapter.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }
                if(adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }
                if(adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceProperties props = adapter.GetIPProperties(); //ipconfig의 IPv4 주소와 기본 게이트웨이에 나오는 정보
                List<string> target = HasIPv4Gateway(props) ? withGateway : withoutGateway;

                foreach(UnicastIPAddressInformation info in props.UnicastAddresses)
                {
                    IPAddress address = info.Address;
                    if(address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }
                    if(IsLinkLocal(address))
                    {
                        continue;
                    }

                    target.Add(address.ToString());
                }
            }

            //gateway 있는 주소가 없으면 나머지라도 반환
            return withGateway.Count > 0 ? withGateway : withoutGateway;
        }

        /// <summary>
        /// IPv4 주소를 가진 어댑터 소유 여부 판별
        /// </summary>
        private bool HasIPv4Gateway(IPInterfaceProperties props)
        {
            foreach(GatewayIPAddressInformation gateway in props.GatewayAddresses)
            {
                IPAddress address = gateway.Address;
                if (address.AddressFamily == AddressFamily.InterNetwork 
                &&  address.Equals(IPAddress.Any) == false)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <returns>주소를 받지 못했을 때 Windows OS가 스스로 붙이는 주소</returns>
        /// <remarks>169.254.x.x </remarks>
        private bool IsLinkLocal(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes(); //IPv4주소를 바이트 4개로 반환해줌 ex) {169,254,1,2}
            return bytes[0] == 169 && bytes[1] == 254;
        }

    }
}
