#if ( UNITY_IOS || UNITY_EDITOR ) && !LIVEAPP_ASSETBUNDLE_STANDALONE //ARKit 패키지는 iOS빌드와 에디터에서만 컴파일되도록 함. windows빌드, 에셋번들 빌드에는 없음
#define ARKIT_AVAILABLE
#endif

using StudioTrackingSDK.Domain;
using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.Collections;
#if ARKIT_AVAILABLE
using UnityEngine.XR.ARKit;
#endif

namespace StudioTrackingSDK.Infrastructure
{
    /// <summary>ARKit face tracking 원본 소스</summary>
    /// <remarks>
    /// ARFaceManager를 구독하는 유일한 클래스. 가공 없이 원본 프레임만 발행
    /// </remarks>
    public class ARKitFaceFrameSource : MonoBehaviour, IFaceFrameSourceDomain
    {
        [SerializeField] private ARFaceManager _faceManager;
        private readonly Subject<FaceTrackingFrame> _onFrame = new Subject<FaceTrackingFrame>();
        public IObservable<FaceTrackingFrame> OnFrame => _onFrame;

        /// <summary> 얼굴 식별 id로 추적 중인 얼굴의 trackableId가 바뀔 때마다 1씩 증가 </summary>
        private int _faceId = 0;
        private bool _hasLastTrackableId = false;
        private TrackableId _lastTrackableId;

#if ARKIT_AVAILABLE
        /// <summary> ARKit BlendShape -> FaceBlendShape 매핑 </summary>
        private Dictionary<ARKitBlendShapeLocation, int> _blendShapeMap;
#endif

        private void Awake()
        {
#if ARKIT_AVAILABLE
            BuildBlendShapeMap();
#endif
        }

        private void OnEnable()
        {
            _faceManager.trackablesChanged.AddListener(OnFaceChanged);
        }

        private void OnDisable()
        {
            _faceManager.trackablesChanged.RemoveListener(OnFaceChanged);
        }

        /// <summary>얼굴 정보 변경 이벤트</summary>
        private void OnFaceChanged(ARTrackablesChangedEventArgs<ARFace> eventArgs)
        {
#if ARKIT_AVAILABLE
            if (ARSession.state != ARSessionState.SessionTracking)
            {
                return;
            }

            // updated -> added 순서로 추적 중인 첫 얼굴 사용
            foreach (ARFace face in eventArgs.updated)
            {
                if(TryEmitFrame(face))
                {
                    return;
                }

            }

            foreach(ARFace face in eventArgs.added)
            {
                if (TryEmitFrame(face))
                {
                    return;
                }
            }

            // 이번 이벤트에 추적 중인 얼굴이 없는 경우(놓침 or 제거 등)
            _onFrame.OnNext(FaceTrackingFrame.CreateLost(_faceId, Time.realtimeSinceStartupAsDouble));
#endif
        }

#if ARKIT_AVAILABLE
        private bool TryEmitFrame(ARFace face)
        {
            if( face == null
            ||  face.trackingState != TrackingState.Tracking)
            {
                return false;
            }

            UpdateFaceId(face.trackableId);

            var frame = new FaceTrackingFrame(
                true,
                _faceId,
                Time.realtimeSinceStartupAsDouble,
                face.transform.rotation,
                face.transform.position,
                ReadBlendShapes(face.trackableId) );

            _onFrame.OnNext(frame);
            return true;
        }

        private void UpdateFaceId(TrackableId trackableId)
        {
            if(_hasLastTrackableId 
            && _lastTrackableId == trackableId)
            {
                return;
            }

            _faceId++;
            _lastTrackableId = trackableId;
            _hasLastTrackableId = true;
        }

        /// <summary>
        /// ARKit BlendShapes을 <see cref="FaceBlendShape"/>순서의 52칸 배열로 읽음
        /// </summary>
        /// <param name="trackableId"></param>
        /// <returns>frame마다 새 배열(<see cref="FaceTrackingFrame"/>이 소유). read 실패 시 전부 0</returns>
        private float[] ReadBlendShapes(TrackableId trackableId)
        {
            var result = new float[FaceTrackingFrame.BlendShapeCount];

            var subsystem = _faceManager.subsystem as ARKitFaceSubsystem;
            if(subsystem == null)
            {
                return result;
            }

            var blendShapesResult = subsystem.TryGetBlendShapes(trackableId, Allocator.Temp);
            if(blendShapesResult.status.IsSuccess() == false)
            {
                return result;
            }

            using var blendShapes = blendShapesResult.value;

            for(int i = 0; i < blendShapes.Length; i++)
            {
                var loc = blendShapes[i].AsARKitBlendShapeLocation();

                if (_blendShapeMap.TryGetValue(loc, out int index) )
                {
                    result[index] = blendShapes[i].weight;
                }
            }

            return result;
        }

        /// <summary> ARKit enum -> FaceBlendShape으로 변환 dict 생성 </summary>
        private void BuildBlendShapeMap()
        {
            _blendShapeMap = new Dictionary<ARKitBlendShapeLocation, int>();

            foreach(ARKitBlendShapeLocation loc in Enum.GetValues( typeof(ARKitBlendShapeLocation) ) )
            {
                if(Enum.TryParse(loc.ToString(), out FaceBlendShape shape))
                {
                    _blendShapeMap[loc] = (int)shape;
                }
                else
                {
                    Debug.LogWarning($"[ARKitFaceFrameSource]FaceBlendShape에 매핑되는 항목이 없음 : {loc}");
                }
            }

            if(_blendShapeMap.Count != FaceTrackingFrame.BlendShapeCount)
            {
                Debug.LogWarning($"[ARKitFaceFrameSource]변환된 blendShape개수가 다릅니다.{_blendShapeMap.Count} : {FaceTrackingFrame.BlendShapeCount}");
            }
        }
#endif
    }

}
