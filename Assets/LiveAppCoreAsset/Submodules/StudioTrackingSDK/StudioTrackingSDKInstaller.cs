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

        //임시 테스트용 삭제 예정 @OH 26.11.25
        [SerializeField] private DebugFaceFrameSource _debugFrameSource = null;
        [SerializeField] private bool _useDebugFrameSource = false;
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

            Container
                .Bind<IFaceFrameSourceDomain>()
                .FromInstance(SelectFrameSource());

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


        private IFaceFrameSourceDomain SelectFrameSource()
        {
#if UNITY_EDITOR
            if(_useDebugFrameSource)
            {
                if(_debugFrameSource == null)
                {
                    Debug.LogError("[StudioTrackingSDKInstaller] 더미 소스 사용이 켜져 있지만 _debugFrameSource가 비어 있습니다.");
                }

                return _debugFrameSource;
            }
#endif
            if(_arkitFrameSource == null)
            {
                Debug.LogError("[StudioTrackingSDKInstaller] _arkitFrameSource가 비어 있습니다.");
            }

            return _arkitFrameSource;
        }
    }
}
