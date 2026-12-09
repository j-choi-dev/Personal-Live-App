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
            CancelScan();
            _disposables.Dispose();
        }
        //-----------------------------------------------<implements>

        /// <summary>text가 우리 앱의 QR 형식이면 스캔하고 아니면 계속 스캔</summary>
        private void OnScanned(string text)
        {
            if(FaceLinkQRPayLoad.TryParse(text, out FaceLinkQRPayLoad payload) == false)
            {
                _onUnknownQRScanned.OnNext(Unit.Default);
                return;
            }

            StopAndResume();
            _onPayloadScanned.OnNext(payload); //정리 끝낸 후 마지막에 발행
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
