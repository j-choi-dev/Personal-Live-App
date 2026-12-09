

namespace StudioTrackingSDK.Domain
{
    /// <summary>
    /// 얼굴 추적 세션 제어
    /// </summary>
    /// <remarks> 
    /// 세션 멈추면 추적 멈추고 카메라 해제 -> 다른 기능 (QR스캔 등)이 카메라를 쓸 수 있도록 해야 하기때문
    /// </remarks>
    public interface ITrackingSessionDomain
    {
        /// <summary>Pause로 멈춘 상태인지</summary>
        bool IsPaused { get; }

        /// <summary>얼굴 추적 세션 정지</summary>
        void Pause();

        /// <summary>Pause로 멈춘 경우 다시 실행</summary>
        void Resume();

        //TODO 추후 카메라 미리 보기 기능 추가 시 여기서 @OH 26.12.09
    }
}
