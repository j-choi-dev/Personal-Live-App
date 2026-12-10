using System.Security.Cryptography;

namespace StudioNetworkSDK.Domain
{
    /// <summary> 연결 코드 검사 결과 </summary>
    public enum FaceLinkCodeCheckResult
    {
        Match = 0,          // 맞음
        Wrong = 1,          // 틀림. 재시도는 가능
        TooManyAttempts = 2,// 틀림. 실패 횟수 초과로 코드 재생성
    }

    /// <summary>
    /// 연결 코드와 실패 횟수 규칙에 대한 클래스
    /// </summary>
    /// <remarks>
    /// 메인 스레드에서만 사용
    /// </remarks>
    public class FaceLinkPairingCode
    {
        public const int MaxFailures = 5;
        /// <summary> 코드 최대 범위 0~999999 </summary>
        private const int CodeCount = 1000000;
        /// <summary> 현재 코드 </summary>
        public uint Current { get; private set; }
        private int _failureCount;

        public FaceLinkPairingCode()
        {
            Regenerate();
        }

        public FaceLinkCodeCheckResult Check(uint code)
        {
            if(code == Current)
            {
                _failureCount = 0;
                return FaceLinkCodeCheckResult.Match;
            }

            _failureCount++;
            if(_failureCount < MaxFailures)
            {
                return FaceLinkCodeCheckResult.Wrong;
            }

            Regenerate();
            return FaceLinkCodeCheckResult.TooManyAttempts;
        }

        /// <summary> 이전과 다른 새 코드 생성 </summary>
        public void Regenerate()
        {
            uint previous = Current;

            do
            {
                Current = (uint)RandomNumberGenerator.GetInt32(CodeCount);
            }
            while (Current == previous);

            _failureCount = 0;
        }
    }

    /// <summary>
    /// UDP프레임에 포함시킬 세션 키 발급
    /// </summary>
    /// <remarks>
    /// 보안용이 아니라 이전 연결이나 엉뚱한 송신자의 패킷을 걸러내는 용도
    /// </remarks>
    public static class FaceLinkSessionKey
    {
        /// <summary> 세션 없음을 뜻하는 설정값 </summary>
        public const uint None = 0;

        public static uint Create()
        {
            return (uint)RandomNumberGenerator.GetInt32(1, int.MaxValue);
        }

    }
}
