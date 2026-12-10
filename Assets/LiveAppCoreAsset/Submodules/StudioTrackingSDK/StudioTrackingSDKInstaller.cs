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
        [SerializeField] private ARTrackingSession _trackingSession = null;


        [Header("FaceFrameSource")]
        [Tooltip("iOS Build에서 사용")]
        [SerializeField] private ARKitFaceFrameSource _arkitFrameSource = null;
        [Tooltip("PC(Win) Build와 Editor에서 사용(iPhone이 보낸 frame 수신)")]
        [SerializeField] private UdpFaceFrameSource _udpFrameSource = null;


        public override void InstallBindings()
        {
            //iOS 기본 fps는 30이므로 ARKit fps인 60에 맞춤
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
            Container
                .Bind<DefaultPoseRules>()
                .AsSingle();
            Container
                .Bind<ITrackingSessionDomain>()
                .FromInstance(_trackingSession);
        }

        /// <summary>
        /// 플랫폼 별 FaceFrameSource 선택
        /// </summary>
        /// <remarks>ARKit은 iOS빌드에서만 사용</remarks>
        private IFaceFrameSourceDomain SelectFrameSource()
        {
#if UNITY_IOS && !UNITY_EDITOR
            MonoBehaviour source = _arkitFrameSource;  
#else
            MonoBehaviour source = _udpFrameSource; //PC 빌드, Editor
#endif

            if(source == null)
            {
                Debug.LogError("[StudioTrackingInstaller]선택된 FaceFrameSource가 Inspector에 연결되지 않았습니다.");
                return null;
            }

            return (IFaceFrameSourceDomain)source;
        }


    }
}
