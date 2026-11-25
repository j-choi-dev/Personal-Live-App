using System;
using System.Collections.Generic;
using System.Text;
using UniRx;
using UnityEngine;

namespace StudioTrackingSDK.Domain
{
    /// <summary>
    /// 테스트용 임시 클래스 테스트 후 삭제 예정 @OH 26.11.25
    /// </summary>
    public class DebugFaceFrameSource : MonoBehaviour, IFaceFrameSourceDomain
    {
        [Header("머리 회전 (도)")]
        [SerializeField] private Vector3 _headAmplitude = new Vector3(10f, 20f, 10f); // x: 끄덕임, y: 도리도리, z: 갸웃
        [SerializeField, Min(0f)] private float _headSpeed = 0.3f;                   // 초당 반복 횟수

        [Header("눈")]
        [SerializeField, Min(0.1f)] private float _blinkInterval = 3f;    // 깜빡임 간격 (초)
        [SerializeField, Min(0.05f)] private float _blinkDuration = 0.15f; // 감고 있는 시간 (초)
        [SerializeField, Range(0f, 1f)] private float _gazeAmplitude = 0.5f;

        [Header("상태 흉내")]
        [SerializeField] private bool _simulateLost = false; // 켜면 얼굴을 놓친 프레임만 발행

        private readonly Subject<FaceTrackingFrame> _onFrame = new Subject<FaceTrackingFrame>();
        public IObservable<FaceTrackingFrame> OnFrame => _onFrame;

        private int _faceId = 1;

        private void Update()
        {
            var captureTime = Time.realtimeSinceStartupAsDouble;

            if (_simulateLost)
            {
                _onFrame.OnNext(FaceTrackingFrame.CreateLost(_faceId, captureTime));
                return;
            }

            var time = (float)captureTime;
            var phase = time * _headSpeed * 2f * Mathf.PI;

            // 축마다 주기를 조금씩 달리해서 움직임이 단조롭지 않게 한다
            var headRotation = Quaternion.Euler(
                Mathf.Sin(phase) * _headAmplitude.x,
                Mathf.Sin(phase * 0.7f) * _headAmplitude.y,
                Mathf.Sin(phase * 1.3f) * _headAmplitude.z);

            var blendShapes = new float[FaceTrackingFrame.BlendShapeCount];
            WriteBlink(blendShapes, time);
            WriteGaze(blendShapes, Mathf.Sin(phase * 0.5f) * _gazeAmplitude);

            _onFrame.OnNext(new FaceTrackingFrame(
                true, _faceId, captureTime, headRotation, Vector3.zero, blendShapes));
        }

        /// <summary>
        /// 일정 간격으로 두 눈을 감는다 (ARKit 기준 1 = 감음)
        /// </summary>
        private void WriteBlink(float[] blendShapes, float time)
        {
            var blink = (time % _blinkInterval) < _blinkDuration ? 1f : 0f;

            blendShapes[(int)FaceBlendShape.EyeBlinkLeft] = blink;
            blendShapes[(int)FaceBlendShape.EyeBlinkRight] = blink;
        }

        /// <summary>
        /// 시선을 좌우로 움직인다.
        /// 기존 Eye 계산식 (OutLeft - InLeft + InRight - OutRight) / 2 기준으로 gaze 값이 그대로 나오게 채운다
        /// </summary>
        private void WriteGaze(float[] blendShapes, float gaze)
        {
            if (gaze >= 0f)
            {
                blendShapes[(int)FaceBlendShape.EyeLookOutLeft] = gaze;
                blendShapes[(int)FaceBlendShape.EyeLookInRight] = gaze;
            }
            else
            {
                blendShapes[(int)FaceBlendShape.EyeLookInLeft] = -gaze;
                blendShapes[(int)FaceBlendShape.EyeLookOutRight] = -gaze;
            }
        }

        /// <summary>
        /// 얼굴이 바뀐 상황 흉내 (재캘리브레이션 확인용)
        /// </summary>
        [ContextMenu("얼굴 바뀜 (FaceId 증가)")]
        private void ChangeFace()
        {
            _faceId++;
        }
    }
}
