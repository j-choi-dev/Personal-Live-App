using StudioNetworkSDK.Application;
using UniRx;

namespace LiveAppUI.Model
{
    /// <summary>
    /// UI계층용 Pairing 상태 enum <see cref="FaceLinkConnectionState"/>와 매핑 중
    /// </summary>
    /// <remarks>
    /// Connected만 세 가지로 나뉨
    /// </remarks>
    public enum PairingHostStatus
    {
        Idle = 0,                   //꺼져 있음 - 표시등 회색
        Hosting = 1,                //대기 중   - 표시등 노랑색
        ConnectedButNoData = 2,     //연결됨. 프레임은 안 들어옴 - 표시등 노랑색
        ConnectedButNoFace = 3,     //프레임은 들어오지만 얼굴이 안 보임 - 표시등 초록색
        ConnectedButNoTracking = 4, //정상. 프레임 수신 + 얼굴 감지 o  - 표시등 초록색

    }

    /// <summary>
    /// PC측 Pairing UI 데이터 및 명령 model interface
    /// </summary>
    public interface IPairingHostModel
    {
        /// <summary>Host측 Pairing상태</summary>
        IReadOnlyReactiveProperty<PairingHostStatus> Status { get; }
        IReadOnlyReactiveProperty<string> QRText { get; }
        /// <summary>QR을 흐리게 처리할 건지에 대한 flag</summary>
        IReadOnlyReactiveProperty<bool> IsQRBlurred { get; }
        IReadOnlyReactiveProperty<string> AddressText { get; }
        IReadOnlyReactiveProperty<string> CodeText { get; }
        IReadOnlyReactiveProperty<string> DeviceNameText { get; }

        /// <summary>hosting 시작 시 model측 로직</summary>
        public void Start();
        /// <summary>hosting 종료 시 model측 로직</summary>
        public void Stop();
        /// <summary>연결된 기기 해제 시 model측 로직</summary>
        public void Disconnect();
        /// <summary>세션 인증 코드 재생성 시 model측 로직</summary>
        public void RegenerateCode();
    }
}
