using StudioNetworkSDK.Application;
using UniRx;

namespace LiveAppUI.Model
{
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
        public bool TryStartHosting();
        /// <summary>hosting 종료 시 model측 로직</summary>
        public void StopHosting();
        /// <summary>연결된 기기 해제 시 model측 로직</summary>
        public void Disconnect();
        /// <summary>세션 인증 코드 재생성 시 model측 로직</summary>
        public void RegenerateCode();
    }
}
