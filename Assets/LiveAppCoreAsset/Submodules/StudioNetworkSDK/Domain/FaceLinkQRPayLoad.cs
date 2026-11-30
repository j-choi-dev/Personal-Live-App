using System;
using System.Collections.Generic;
using System.Net;

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// LiveApp용 QRcode 생성에 필요한 데이터 컨테이너 구조체
    /// </summary>
    public readonly struct FaceLinkQRPayLoad
    {
        /// <summary>우리 앱의 QR 텍스트인지 판별할 시작부분</summary>
        public const string Prefix = "facelink://v1?";

        /// <summary>
        /// pc의 ip후보(로컬 환경에 어댑터가 여러 개 있을 수 있으므로) 앞쪽부터 체크
        /// </summary>
        public readonly IReadOnlyList<string> Hosts;

        /// <summary>tcp 제어 포트</summary>
        public readonly int ControlPort;

        /// <summary>연결 세션 코드</summary>
        public readonly uint Code;

        public FaceLinkQRPayLoad(IReadOnlyList<string> hosts, int controlPort, uint code)
        {
            Hosts = hosts ?? Array.Empty<string>();
            ControlPort = controlPort;
            Code = code;
        }

        /// <summary>QR에 넣을 텍스트 생성</summary>
        public string ToText()
        {
            string hosts = string.Join(",", Hosts ?? Array.Empty<string>());
            return $"{Prefix}h={hosts}&p={ControlPort}&c={Code:D6}";
        }

        /// <summary>QR에서 읽은 텍스트 파싱</summary>
        public static bool TryParse(string text, out FaceLinkQRPayLoad payload)
        {
            payload = default;
            if(string.IsNullOrEmpty(text))
            {
                return false;
            }
            if(text.StartsWith(Prefix, StringComparison.Ordinal) == false)
            {
                return false;
            }

            string[] hosts = null;
            int controlPort = 0;
            uint code = 0;
            bool hasCode = false;

            //h=...&p=...&c=...을 &로 자르고 각 부분 별 처음 나오는 =를 기준으로 키와 값으로 나눔
            string query = text.Substring(Prefix.Length);
            foreach(string pair in query.Split('&'))
            {
                int equalsIndex = pair.IndexOf('=');
                if(equalsIndex <= 0 )
                {
                    continue;
                }

                string key = pair.Substring(0, equalsIndex);
                string value = pair.Substring(equalsIndex + 1);

                switch (key)
                {
                    case "h":
                        hosts = value.Split(',');
                        break;
                    case "p":
                        int.TryParse(value, out controlPort);
                        break;
                    case "c":
                        hasCode = uint.TryParse(value, out code) && code <= 999999;
                        break;
                }

            }

            if (hosts == null
            ||  hosts.Length == 0 )
            {
                return false;
            }

            foreach(string host in hosts)
            {
                if(IPAddress.TryParse(host, out _) == false)
                {
                    return false;
                }
            }

            if(controlPort < 1
            || controlPort > IPEndPoint.MaxPort)
            {
                return false;
            }
            if(hasCode == false)
            {
                return false;
            }

            payload = new FaceLinkQRPayLoad(hosts, controlPort, code);
            return true;
        }




    }
}
