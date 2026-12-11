using System;
using StudioNetworkSDK.Domain;
using StudioSystemSDK.Domain;
using StudioTrackingSDK.Domain;
using UniRx;
using UnityEngine;

namespace StudioNetworkSDK.Application
{

    public class FaceLinkQRScanContext : IFaceLinkQRScanContext, IDisposable
    {
        private IQRScannerDomain _scanner;
        private ITrackingSessionDomain _trackingSession;
        private CompositeDisposable _disposables = new CompositeDisposable();

        private ReactiveProperty<bool> _isScanning = new ReactiveProperty<bool>(false);
        public IReadOnlyReactiveProperty<bool> IsScanning => _isScanning;

        private Subject<FaceLinkQRPayLoad> _onPayloadScanned = new Subject<FaceLinkQRPayLoad>();
        public IObservable<FaceLinkQRPayLoad> OnPayloadScanned => _onPayloadScanned;

        private Subject<Unit> _onUnknownQRScanned = new Subject<Unit>();
        public IObservable<Unit> OnUnknownQRScanned => _onUnknownQRScanned;

        public Texture CameraTex => _scanner.CameraTex;
        public bool IsCameraUpsideDown => _scanner.IsCameraUpsideDown;
        public int CameraRotationAngle => _scanner.CameraRotationAngle;

        public FaceLinkQRScanContext(IQRScannerDomain scanner, ITrackingSessionDomain trackingSession)
        {
            _scanner = scanner;
            _trackingSession = trackingSession;

            _scanner.OnScanned
                .Where(_ => _isScanning.Value) 
                .Subscribe(OnScanned)
                .AddTo(_disposables);
        }


        //-----------------------------------------------<implements>
        public bool StartScan()
        {
            if(_isScanning.Value)
            {
                return true;
            }

            _trackingSession.Pause(); //일단 세션이 멈추고 카메라 해제
            if(_scanner.StartScan() == false)
            {
                //scanner쪽 실패 시 세션 재개
                _trackingSession.Resume();
                return false;
            }

            _isScanning.Value = true;
            return true;
        }

        public void CancelScan()
        {
            if(_isScanning.Value == false)
            {
                return;
            }

            StopAndResume();
        }

        public void Dispose()
        {
            _disposables.Dispose();

            // 종료 중에는 카메라만 반남하고 AR 세션 재개나 상태 변경에 대한 알림 이벤트는 발행x
            if(_isScanning.Value)
            {
                _scanner.StopScan();
            }
            
        }
        //-----------------------------------------------<implements>

        /// <summary>QR을 읽으면 종류와 상관없이 스캔을 끝내고 결과를 알림</summary>
        private void OnScanned(string text)
        {
            StopAndResume();

            if(FaceLinkQRPayLoad.TryParse(text, out FaceLinkQRPayLoad payload) == false)
            {
                _onUnknownQRScanned.OnNext(Unit.Default);
                return;
            }

            _onPayloadScanned.OnNext(payload); 
        }

        /// <summary>
        /// 스캔 정지 -> 얼굴 추적 세션 재개 -> 상태 갱신
        /// </summary>
        private void StopAndResume()
        {
            _scanner.StopScan();
            _trackingSession.Resume();
            _isScanning.Value = false;
        }

    }
}
