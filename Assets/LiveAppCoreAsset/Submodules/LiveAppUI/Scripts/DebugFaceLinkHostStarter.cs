using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveApp
{
    /// <summary>
    /// FaceLink 호스트 수동 조작과 상태 로그 (임시, 5단계 UI 전까지 사용)
    /// </summary>
    public class DebugFaceLinkHostStarter : MonoBehaviour
    {
        [SerializeField] private int _controlPort = FaceLinkPorts.DefaultControlPort;
        [SerializeField] private int _dataPort = FaceLinkPorts.DefaultDataPort;

        [Tooltip("Play 시작 시 자동으로 대기 시작")]
        [SerializeField] private bool _startOnPlay = false;

        private IFaceLinkHostContext _context;

        [Inject]
        private void Construct(IFaceLinkHostContext context)
        {
            _context = context;

            // ReactiveProperty는 구독하는 순간 현재 값을 한 번 보내므로 시작 상태도 함께 찍힌다
            _context.State
                .Subscribe(state => Log($"상태: {state}"))
                .AddTo(this);

            _context.PairingCode
                .Subscribe(code => Log($"연결 코드: {code:D6}"))
                .AddTo(this);

            _context.ConnectedDeviceName
                .Subscribe(name => Log(string.IsNullOrEmpty(name) ? "연결된 기기 없음" : $"연결된 기기: {name}"))
                .AddTo(this);

            _context.IsReceivingFrames
                .Subscribe(receiving => Log(receiving ? "프레임 수신 중" : "프레임 안 들어옴"))
                .AddTo(this);

            _context.IsFaceDetected
                .Subscribe(detected => Log(detected ? "얼굴 감지" : "얼굴 없음"))
                .AddTo(this);

            _context.HostAddresses
                .Subscribe(list => Log(list.Count == 0 ? "주소 없음" : $"주소: {string.Join(", ", list)}"))
                .AddTo(this);
        }

        private void Start()
        {
            if (_startOnPlay)
            {
                StartHosting();
            }
        }

        [ContextMenu("대기 시작")]
        private void StartHosting()
        {
            if (IsReady() == false) return;

            bool started = _context.StartHosting(_controlPort, _dataPort);
            Log(started
                ? $"대기 시작 (TCP {_controlPort}, UDP {_dataPort})"
                : "대기 시작 실패 (이미 대기 중이거나 포트를 열지 못함)");
        }

        [ContextMenu("대기 정지")]
        private void StopHosting()
        {
            if (IsReady() == false) return;
            _context.StopHosting();
        }

        [ContextMenu("새 코드")]
        private void RegenerateCode()
        {
            if (IsReady() == false) return;
            _context.RegenerateCode();
        }

        [ContextMenu("기기 끊기")]
        private void DisconnectDevice()
        {
            if (IsReady() == false) return;
            _context.DisconnectDevice();
        }

        /// <summary>
        /// 주입은 Play 중에만 일어나므로, 에디터 상태에서 메뉴를 누른 경우를 막는다
        /// </summary>
        private bool IsReady()
        {
            if (_context != null) return true;

            Debug.LogWarning("[FaceLinkHost] Play 중에만 사용할 수 있어요.");
            return false;
        }

        private static void Log(string message)
        {
            Debug.Log($"[FaceLinkHost] {message}");
        }
    }
}
