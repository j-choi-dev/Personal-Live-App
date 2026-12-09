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
        [SerializeField] private FaceTracker _faceTracker = null;
        [SerializeField] private EyeTracker _eyeTracker = null;
        [SerializeField] private BodyTracker _bodyTracker = null;
        [SerializeField] private OVRLipSyncVowelSource _ovrLipsync = null;
        [SerializeField] private ARKitFaceFrameSource _arkitFrameSource = null;
        [SerializeField] private ARTrackingSession _trackingSession = null;

        //<test>임시 테스트용 삭제 예정 @OH 26.11.25
        [SerializeField] private DebugFaceFrameSource _debugFrameSource = null;
        [SerializeField] private UdpFaceFrameSource _udpFrameSource = null;
        [SerializeField] private EditorFrameSource _editorFrameSource = EditorFrameSource.ARKit;
        private enum EditorFrameSource
        {
            ARKit,
            Debug,
            Udp,
        }
        // </test>

        public override void InstallBindings()
        {
            //iOS 빌드 테스트용  삭제 or 더 적절한 곳에 옮길 예정 @OH 26.12.02
#if UNITY_IOS && !UNITY_EDITOR
            UnityEngine.Application.targetFrameRate = 60;
#endif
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
            Container
                .Bind<DefaultPoseRules>()
                .AsSingle();
            Container
                .Bind<ITrackingSessionDomain>()
                .FromInstance(_trackingSession);
        }


        //<test> @OH 테스트용 이후 삭제 예정
        private IFaceFrameSourceDomain SelectFrameSource()
        {
#if UNITY_EDITOR
            MonoBehaviour source = _editorFrameSource switch
            {
                EditorFrameSource.Debug => _debugFrameSource,
                EditorFrameSource.Udp => _udpFrameSource,
                _ => _arkitFrameSource,
            };
#elif UNITY_STANDALONE
    MonoBehaviour source = _udpFrameSource;
#else
    MonoBehaviour source = _arkitFrameSource;
#endif
            if (source == null)
            {
                Debug.LogError("[StudioTrackingSDKInstaller] 선택된 얼굴 원본 소스가 Inspector에서 비어 있어요.");
                return null;
            }

            return (IFaceFrameSourceDomain)source;
        }
        //</test>
    }
}
