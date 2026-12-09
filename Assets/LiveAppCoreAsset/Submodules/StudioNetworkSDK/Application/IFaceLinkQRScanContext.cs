using StudioNetworkSDK.Domain;
using System;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Application
{
    /// <summary>
    /// FaceLink Pairing Client측 QR스캔 usecase
    /// </summary>
    /// ARSession을 통한 얼굴 추적 세션 멈춤 -> QR 스캔 -> 우리 QR URL형식이면 스캔 정지하고 얼굴 추적 세션 재개
    public interface IFaceLinkQRScanContext
    {
        /// <summary>스캔 중인가</summary>
        IReadOnlyReactiveProperty<bool> IsScanning { get; }
        /// <summary> 읽은 FaceLink QR를 발행 </summary>
        IObservable<FaceLinkQRPayLoad> OnPayloadScanned { get; }
        /// <summary>우리 앱 형식의 QR이 아닌 경우</summary>
        IObservable<Unit> OnUnknownQRScanned { get; }

        /// <summary>화면 렌더용 카메라 영상. 스캔 중이 아니면 null</summary>
        Texture CameraTex { get; }
        /// <summary>영상이 위 아래도 뒤집혀져 있는 지</summary>
        bool IsCameraUpsideDown { get; }
        /// <summary>영상을 제대로 보려면 돌려야 할 각도 </summary>
        int CameraRotationAngle { get; }

        /// <summary>
        /// 얼굴 추적 세션을 멈추고 스캔 시작
        /// </summary>
        /// <returns>카메라 자원 할당 못 받으면 false -> 얼굴 추적 세션 재개</returns>
        bool StartScan();

        /// <summary>스캔 멈추고 얼굴 추적 세션 재개</summary>
        void CancelScan();

    }
}
