using StudioTrackingSDK.Domain;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace StudioTrackingSDK.Infrastructure
{
    /// <summary>
    /// <see cref="ARSession"/>을 통해 얼굴을 추적하는 세션을 제어하는 클래스
    /// </summary>
    /// <remarks> ARSession을 해제해야 ARKit이 카메라 자원을 놓아서 다른 기능에서 사용 가능해짐</remarks>
    public class ARTrackingSession : MonoBehaviour,ITrackingSessionDomain
    {
        [SerializeField] private ARSession _session = null;
        private bool _isPaused = false;
        public bool IsPaused => _isPaused;

        public void Pause()
        {
            //pause상태
            if(_isPaused)
            {
                return;
            }
            //ARSession 꺼진 상태
            if(_session.enabled == false)
            {
                return;
            }

            _session.enabled = false;
            _isPaused = true;
        }

        public void Resume()
        {
            if (_isPaused == false)
            {
                return;
            }
            if(_session == false)
            {
                return;
            }

            _session.enabled = true;
            _isPaused = false;
        }
    }
}
