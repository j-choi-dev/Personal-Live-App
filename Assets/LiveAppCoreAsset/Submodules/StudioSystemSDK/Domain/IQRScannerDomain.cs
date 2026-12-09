using System;
using UnityEngine;

namespace StudioSystemSDK.Domain
{
    /// <summary>
    /// ZXing Plugin을 통한 QR scanner interface
    /// </summary>
    public interface IQRScannerDomain
    {
        /// <summary>읽은 QR URL</summary>
        IObservable<string> OnScanned { get; }

        /// <summary>스캔 중인 상태인지</summary>
        bool IsScanning { get; }

        /// <summary>영상이 위 아래도 뒤집혀져 있는 지</summary>
        bool IsCameraUpsideDown { get; }

        /// <summary>
        /// 화면 렌더용 카메라 영상. 스캔 중이 아니면 null
        /// </summary>
        Texture CameraTex { get; }

        /// <summary>영상을 제대로 보려면 돌려야 할 각도</summary>
        int CameraRotationAngle { get; }


        /// <summary>후면 카메라로 스캔 시작</summary>
        /// <returns>카메라 열지 못하면 false</returns>
        bool StartScan();

        /// <summary>스캔 중지 후 카메라 해제</summary>
        void StopScan();
    }
}
