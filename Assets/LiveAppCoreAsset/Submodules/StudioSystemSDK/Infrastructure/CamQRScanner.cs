using Cysharp.Threading.Tasks;
using StudioSystemSDK.Domain;
using System;
using UniRx;
using UnityEngine;
using ZXing;

namespace StudioSystemSDK.Infrastructure
{
    /// <summary>
    /// WebCamTexture 후면 카메라 + ZXing으로 QR 스캔
    /// </summary>
    public class CamQRScanner : IQRScannerDomain, IDisposable
    {

        /// <summary>QR 디코딩 간격</summary>
        private const int DecodingIntervalMS = 500;
        //요청 해상도 
        private const int RequestedWidth = 640;
        private const int RequestedHeight = 480;
        /// <summary>WebCamTexture는 첫 프레임 전까지 16x16을 보고함</summary>
        private const int NotReadySize = 16;

        private WebCamTexture _camera;

        /// <summary>
        /// ZXing Plugin 중 옵션을 QR_CODE로 설정해서 QR만 read하도록 가능함
        /// </summary>
        private BarcodeReader _reader 
            = new BarcodeReader { Options = { PossibleFormats = new[] { BarcodeFormat.QR_CODE} } };

        /// <summary>프레임 픽셀 버퍼</summary>
        /// <remarks>크기 같은 경우 재사용해서 GC부담 감소</remarks>
        private Color32[] _pixels;

        /// <summary>
        /// 시작, 정지마다 ++ -> 옛 디코딩 과정과 구분하기 위한 용도
        /// </summary>
        private int _generation;
        /// <summary>후면 카메라 이름</summary>
        private string _backCameraName;

        private Subject<string> _onScanned = new Subject<string>();
        public IObservable<string> OnScanned => _onScanned;
        public Texture CameraTex => _camera;
        public bool IsScanning => _camera != null; //스캔할 때만 해당 카메라를 할당해서 사용함

        public bool IsCameraUpsideDown => _camera != null && _camera.videoVerticallyMirrored;

        public int CameraRotationAngle => _camera != null ? _camera.videoRotationAngle : 0;


        ///<remarks>
        /// 카메라 목록 조회는 ARKit이 카메라를 쓰는 중에 하면 처리 시간이 길어짐 (리팩 전 약 9초 정도 소요)
        /// 얼굴 추적 세션이 카메라를 잡기 전, 앱 시작 시 미리 조회하는 방식으로 변경 (리팩 후 약 0.2초 소요) @OH 26.12.10
        /// </remarks>
        public CamQRScanner()
        {
            _backCameraName = FindBackCamera();
        }

        //---------------------------------------------------------------------------------<implements>
        public bool StartScan()
        {
            if(IsScanning)
            {
                return true;
            }
            if(UnityEngine.Application.HasUserAuthorization(UserAuthorization.WebCam) == false )
            {
                Debug.LogWarning("[CamQRScanner] 카메라 권한이 없습니다.");
                return false;
            }
            //생성 시 찾아 둔 이름 사용하고 그때 못 찾았을 경우를 대비
            if (_backCameraName == null)
            {
                _backCameraName = FindBackCamera();
            }
            if (_backCameraName == null)
            {
                Debug.LogWarning("[CamQRScanner] 사용할 카메라가 없습니다.");
                return false;
            }

            _camera = new WebCamTexture(_backCameraName, RequestedWidth, RequestedHeight);
            _camera.Play();

            _generation++;
            ScanLoop(_camera, _generation).Forget();
            return true;
        }

        public void StopScan()
        {
            if(_camera == null)
            {
                return;
            }

            _generation++; //진행 중인 루프는 다음 확인에서 끝남
            _camera.Stop();
            UnityEngine.Object.Destroy(_camera); // Texture는 GC대상이 아니라서 직접 해제해야 함
            _camera = null;
        }

        public void Dispose()
        {
            StopScan();
            _onScanned.Dispose();
        }
        //---------------------------------------------------------------------------------</implements>

        /// <summary>
        /// DecodingIntervalMS 간격으로 디코딩 Loop. 시작, 정지가 바뀌면 탈출
        /// </summary>
        /// <remarks>현재 메인스레드에서 작동하는데 혹여나 실기기에서 버벅인다면 백그라운드 스레드로 옮기는 것도 고려</remarks>
        private async UniTaskVoid ScanLoop(WebCamTexture camera, int generation)
        {
            while(true)
            {
                await UniTask.Delay(DecodingIntervalMS,  true);
                //디코딩 루프 처리 식별
                if(generation != _generation) 
                {
                    return;
                }

                string text = Decode(camera);
                if(text != null)
                {
                    _onScanned.OnNext(text);
                }
            }
        }

        /// <summary>QR URL 디코딩</summary>
        /// <returns>디코딩한 문자열. QR이 없거나 camera 렌더화면이 없으면 null</returns>
        private string Decode(WebCamTexture camera)
        {
            //아직 첫 프레임 전
            if(camera.width <= NotReadySize)
            {
                return null;
            }

            int pixelCount = camera.width * camera.height;
            if(_pixels == null 
            || _pixels.Length != pixelCount)
            {
                _pixels = new Color32[pixelCount];
            }

            camera.GetPixels32(_pixels);
            Result result = _reader.Decode(_pixels, camera.width, camera.height);
            return result?.Text;
        }

        /// <summary>후면 카메라 device name 찾아서 반환</summary>
        /// <returns>후면 카메라 없으면 첫 카메라를, 아예 없으면 null</returns>
        private string FindBackCamera()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            if(devices.Length == 0)
            {
                return null;
            }

            foreach(WebCamDevice device in devices)
            {
                if(device.isFrontFacing == false)
                {
                    return device.name;
                }
            }

            return devices[0].name;
        }

    }
}
