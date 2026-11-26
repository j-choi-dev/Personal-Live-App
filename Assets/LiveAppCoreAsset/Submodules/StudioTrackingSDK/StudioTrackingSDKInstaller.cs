using StudioNetworkSDK.Infrastructure;
using StudioTrackingSDK.Application;
using StudioTrackingSDK.Domain;
using StudioTrackingSDK.Infrastructure;
using UnityEngine;
using Zenject;


namespace StudioResourceSDK.Application
{
    public class StudioTrackingSDKInstaller : MonoInstaller
    {
        [SerializeField] private FaceTraker _faceTracker = null;
        [SerializeField] private EyeTracker _eyeTracker = null;
        [SerializeField] private BodyTracker _bodyTracker = null;
        [SerializeField] private OVRLipSyncVowelSource _ovrLipsync = null;
        [SerializeField] private ARKitFaceFrameSource _arkitFrameSource = null;

        //<test>임시 테스트용 삭제 예정 @OH 26.11.25
        [SerializeField] private DebugFaceFrameSource _debugFrameSource = null;
        [SerializeField] private UdpFaceFrameSource _udpFrameSource = null;
        [SerializeField] private EditorFrameSource _editorFrameSource = EditorFrameSource.ARKit;
        private enum EditorFrameSource
        {
            ARKit,
            Debug,
            UdpLoopback,
        }
        // </test>

        public override void InstallBindings()
        {
            Container
                .Bind<IFaceTrackingContext>()
                .To<FaceTrackingContext>()
                .AsSingle();
            Container
                .Bind<IEyeTrackingContext>()
                .To<EyeTrackingContext>()
                .AsSingle();
            Container
                .Bind<IBodyTrackingContext>()
                .To<BodyTrackingContext>()
                .AsSingle();
            Container
                .Bind<ILipSyncContext>()
                .To<LipSyncContext>()
                .AsSingle();

            //<test> @OH 테스트용 추후 삭제 예정
            Container
                .Bind<IFaceFrameSourceDomain>()
                .FromInstance(SelectFrameSource());
            //</test>

            Container
                .Bind<IFaceTrackingDomain>()
                .FromInstance( _faceTracker );
            Container
                .Bind<IEyeTrackingDomain>()
                .FromInstance( _eyeTracker );
            Container
                .Bind<IBodyTrackingDomain>()
                .FromInstance(_bodyTracker);
            Container
                .Bind<ILipSyncDomain>()
                .FromInstance( _ovrLipsync );
        }


        //<test> @OH 테스트용 이후 삭제 예정
        private IFaceFrameSourceDomain SelectFrameSource()
        {
#if UNITY_EDITOR
            switch (_editorFrameSource)
            {
                case EditorFrameSource.Debug:
                    {
                        if(_debugFrameSource == null)
                        {
                            Debug.LogWarning($"[StudioTrackingInstaller]_debugFrameSource == null 입니다.");
                        }
                        return _debugFrameSource;
                    }
                case EditorFrameSource.UdpLoopback:
                    {
                        if(_udpFrameSource == null)
                        {
                            Debug.LogWarning($"[StudioTrackingInstaller]_udpFrameSource == null 입니다.");
                        }
                        return _udpFrameSource;
                    }
            }
#endif
            if (_arkitFrameSource == null)
            {
                Debug.LogError("[StudioTrackingSDKInstaller] _arkitFrameSource가 비어 있습니다.");
            }

            return _arkitFrameSource;
        }
        //</test>
    }
}
