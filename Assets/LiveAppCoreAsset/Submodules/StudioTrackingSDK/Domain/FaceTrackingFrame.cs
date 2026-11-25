using System;
using UnityEngine;

namespace StudioTrackingSDK.Domain
{
    /// <summary>
    /// FaceTracking 원본 프레임.
    /// 소스 -> 적용 측으로 전달되는 가공 전 데이터
    /// </summary>
    /// <remarks>
    /// Frame은 한 순간 측정한 얼굴 데이터를 나타내는 의미로 사용하였음. Sample, Snapshot같은 의미.
    /// </remarks>
    public readonly struct FaceTrackingFrame
    {
        /// <summary><see cref="FaceBlendShape"/>의 개수와 동일해야 함"/></summary>
        public const int BlendShapeCount = 52;

        /// <summary> 얼굴 추적을 놓친 프레임용 0배열.</summary>
        /// <remarks>
        /// 공유필드로 만들어서 매번 배열을 새로 만들지 않도록 함
        /// </remarks>
        private static readonly float[] EmptyBlendShapes = new float[BlendShapeCount];

        /// <summary> 생성자로 받은 배열 그대로 저장 </summary>
        /// <remarks>
        /// 외부에 read만 제공해서 struct가 복사돼도 내용이 바뀌지 않도록 함
        /// </remarks>
        private readonly float[] _blendShapes;

        public bool IsTracking { get; }

        /// <summary> face 식별 id로 얼굴이 새로 잡힐 때마다 1씩 증가 </summary>
        public int FaceId { get; }

        public double CaptureTime { get; }

        public Quaternion HeadRotation { get; }

        public Vector3 HeadPosition { get; }

        /// <summary>배열을 복사하지 않고 보관하므로 호출한 쪽은 넘긴 뒤 이 배열을 다시 사용하면 안됨 </summary>
        public FaceTrackingFrame(
            bool isTracking,
            int faceId,
            double captureTime,
            Quaternion headRotation,
            Vector3 headPosition,
            float[] blendShapes
            )
        {
            if (blendShapes == null
             || blendShapes.Length != BlendShapeCount)
            {
                throw new ArgumentException($"blendShapes의 개수는 {BlendShapeCount}개여야 합니다.", nameof(blendShapes));
            }

            IsTracking = isTracking;
            FaceId = faceId;
            CaptureTime = captureTime;
            HeadRotation = headRotation;
            HeadPosition = headPosition;
            _blendShapes = blendShapes;
        }

        /// <summary>얼굴 놓친 경우의 프레임 생성</summary>
        public static FaceTrackingFrame CreateLost(int faceId, double captureTime)
        {
            return new FaceTrackingFrame(
                false,
                faceId,
                captureTime,
                Quaternion.identity,
                Vector3.zero,
                EmptyBlendShapes);
        }

        /// <summary>blendShape 값 getter </summary>
        public float GetBlendShape(FaceBlendShape shape)
        {
            //default 키워드 사용하면 배열이 null이라서 0으로 처리
            if(_blendShapes == null)
            {
                return 0.0f;
            }

            return _blendShapes[(int)shape];
        }
    }
}