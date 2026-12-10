

namespace StudioNetworkSDK.Domain
{
    /// <summary>
    /// 시퀀스 번호를 통해 오래된 패킷or 중복 패킷을 걸러냄
    /// </summary>
    public class FaceLinkSequenceFilter
    {
        private bool _hasLast = false;
        private uint _last = 0;

        public bool TryAccept(uint seq)
        {
            //오래됐거나 중복
            if(_hasLast && IsNewer(seq, _last) == false)
            {
                return false;
            }

            _last = seq;
            _hasLast = true;
            return true;
        }

        /// <remarks>
        /// 새 세션 시 호출되며 다음에 오는 seq번호 무조건 받아들임
        /// </remarks>
        public void Reset()
        {
            _hasLast = false;
            _last = 0;
        }

        /// <summary>
        /// candidate가 last보다 최신인지 판별
        /// </summary>
        public bool IsNewer(uint candidate, uint last)
        {
            // uint 뺄셈은 넘치면 한 바퀴 돌고 그 결과를 int로 보면
            // 앞으로 몇 칸인지 뒤로 몇 칸인지가 됨. 시리얼 번호 산술, RFC 1982방식 사용
            return (int)(candidate - last) > 0;
        }
    }
}
