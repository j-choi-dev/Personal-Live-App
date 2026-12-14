using StudioNetworkSDK.Domain;
using System.Net;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Net.Sockets;


namespace StudioNetworkSDK.Infrastructure
{
    /// <summary>
    /// 해당 기기의 네트워크 어댑터 목록에서 LAN IPv4 주소 후보를 고르는 클래스
    /// </summary>
    /// <remarks>
    /// 운영체제가 실제로 쓰는 경로의 IP를 맨 앞에 설정
    /// </remarks>
    public class LocalNetworkAddressProvider : ILocalNetworkAddressDomain
    {
        /// <summary>
        /// 실제로 패킷을 보내진 않고 타겟endpoint에 도달하기 위해 어떤 ip를 써야하는 지 OS에게 묻는 용도
        /// </summary>
        private static IPEndPoint RouteProbeTarget = new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53);

        public IReadOnlyList<string> GetLocalAddresses()
        {
            var withGateway = new List<string>();
            var withoutGateway = new List<string>();

            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())  //cmd 창에 ipconfig 입력 시 나오는 adapter목록을 코드를 얻을 수 있음
            {
                if(nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }
                if(nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }
                if(nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceProperties props = nic.GetIPProperties(); //ipconfig의 IPv4 주소와 기본 게이트웨이에 나오는 정보
                bool hasGateway = HasIPv4Gateway(props);

                foreach(var unitcast in props.UnicastAddresses)
                {
                    IPAddress address = unitcast.Address;

                    if(address.AddressFamily != AddressFamily.InterNetwork) //IPv4가 아니면 넘김
                    {
                        continue;
                    }
                    if(IPAddress.IsLoopback(address))  //루프백 ip면 넘김
                    {
                        continue;
                    }
                    if(IsLinkLocal(address)) //주소를 받지 못한 경우 넘김
                    {
                        continue;
                    }

                    if(hasGateway)  //gateway 존재 여부에 따라 분기
                    {
                        withGateway.Add(address.ToString());
                    }
                    else
                    {
                        withoutGateway.Add(address.ToString());
                    }
                }// inner foreach
            }// outer foreach

            //gateway 있는 어댑터들 우선, 없으면 없는 어댑터로라도 대체
            List<string> result = withGateway.Count > 0 ? withGateway : withoutGateway;
            MoveToFront(result, FindPrimaryAddress());
            return result;
        }

        /// <summary>
        /// IPv4 주소를 가진 어댑터 소유 여부 판별
        /// </summary>
        private bool HasIPv4Gateway(IPInterfaceProperties props)
        {
            foreach(var gateway in props.GatewayAddresses)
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

        /// <returns>주소를 받지 못했을 때 Windows OS가 스스로 붙이는 주소</returns>
        /// <remarks>169.254.x.x </remarks>
        private bool IsLinkLocal(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes(); //IPv4주소를 바이트 4개로 반환해줌 ex) {169,254,1,2}
            return bytes[0] == 169 && bytes[1] == 254;
        }

        /// <summary> OS가 외부로 나갈 때 고르는 로컬IP  </summary>
        /// <returns>경로가 없으면 null</returns>
        private string FindPrimaryAddress()
        {
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {   //udp connect는 패킷을 보내지 않고 목적지와 로컬 주소만 정함
                    socket.Connect(RouteProbeTarget);
                    return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
                }
            }
            catch(SocketException)
            {
                return null;
            }
        }

        /// <summary>
        /// primary가 ip후보에 있을 때만 맨 앞으로 옮기고 없으면 x
        /// </summary>
        private void MoveToFront(List<string>addresses, string primary)
        {
            if(primary == null)
            {
                return;
            }
            if(addresses.Remove(primary) == false)
            {
                return;
            }

            addresses.Insert(0, primary);
        }


    }
}
