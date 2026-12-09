using StudioNetworkSDK.Application;
using System;
using UnityEngine;
using UniRx;

namespace LiveAppUI.Model
{
    /// <summary>
    /// UI계층용 iPhone측 Pairing 상태 enum <see cref="FaceLinkClientState"/>
    /// </summary>
    public enum PairingClientStatus
    {
        Idle = 0,
        Connecting = 1,
        Reconnecting = 2,
        ConnectedButNoFace = 3,
        ConnectedTracking = 4,
    }

    /// <summary>
    /// iPhone측 Pairing model interface
    /// </summary>
    public interface IPairingClientModel
    {
        //----------------------------------------------------<CoreField>
        /// <summary> Client측 Pairing 상태</summary>
        IReadOnlyReactiveProperty<PairingClientStatus> Status { get; }
        /// <summary>연결된 pc주소</summary>
        IReadOnlyReactiveProperty<string> AddressText { get; }
        /// <summary>입력 오류나 연결이 멈춘 이유</summary>
        IReadOnlyReactiveProperty<string> MessageText { get; }
        /// <summary> 화면 자동 꺼짐을 막을 건지에 대한 flag </summary>
        IReadOnlyReactiveProperty<bool> KeepScreenAwake { get; }
        /// <summary> QR스캔 중인지 </summary>
        /// <summary>마지막에 연결 성공한 pc주소. inputfield 미리 채우기용</summary>
        string LastHostAddress { get; }
        //----------------------------------------------------</CoreField>

        //--------------------------------------------------------------<QRScanField>
        //추후 미리 보기 기능 구현할 경우를 대비해 카메라 렌더 화면이 헷갈리지 않도록 Scan어미를 추가
        IReadOnlyReactiveProperty<bool> IsScanning { get; }
        /// <summary> QR로 읽은 값 -> inputfield에 채워짐</summary>
        IObservable<(string Address, string Code)> OnScannedInput { get; }
        /// <summary>스캔 화면 렌더용 카메라 영상</summary>
        Texture ScanCameraTex { get; }
        /// <summary>스캔 영상을 제대로 보려면 돌려야 할 각도</summary>
        int ScanCameraRotationAngle { get; }
        /// <summary>스캔 영상이 위 아래도 뒤집혀져 있는 지</summary>
        bool IsScanCameraUpsideDown { get; }
        //--------------------------------------------------------------</QRScanField>

        /// <summary> 입력 검증 후 연결 시작 시 model측 로직 </summary>
        /// <returns>입력이 잘못됐거나 시작하지 못하면 false</returns>
        bool Connect(string address, string code);

        /// <summary> 시도 취소를 포함한 연결 해제 시 model측 로직 </summary>
        void Disconnect();

        /// <summary>QR 스캔 시작 시 model 측 로직</summary>
        void StartScan();
        /// <summary>QR 스캔 취소 시 model 측 로직</summary>
        void CancelScan();
    }
}
