using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using System;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveApp
{
    /// <summary>
    /// FaceLink 클라이언트 수동 조작과 상태 로그 (임시, 6-2 UI 전까지 사용)
    /// </summary>
    public class DebugFaceLinkClientStarter : MonoBehaviour
    {
        [Tooltip("PC 주소. 여러 개면 쉼표로 구분 (앞에서부터 시도)")]
        [SerializeField] private string _hosts = "127.0.0.1";
        [SerializeField] private int _controlPort = FaceLinkPorts.DefaultControlPort;

        [Tooltip("PC 화면의 연결 코드 6자리")]
        [SerializeField] private string _code = "";

        private IFaceLinkClientContext _context;

        [Inject]
        private void Construct(IFaceLinkClientContext context)
        {
            _context = context;

            // 구독하는 순간 현재 값을 한 번 보내므로 시작 상태도 찍힘
            _context.State
                .Subscribe(state => Log($"상태: {state}"))
                .AddTo(this);

            _context.StopReason
                .Subscribe(LogStopReason)
                .AddTo(this);

            _context.HostAddress
                .Subscribe(address => Log(string.IsNullOrEmpty(address) ? "연결된 PC 없음" : $"연결된 PC: {address}"))
                .AddTo(this);

            _context.IsFaceDetected
                .Subscribe(detected => Log(detected ? "얼굴 감지" : "얼굴 없음"))
                .AddTo(this);
        }

        [ContextMenu("연결")]
        private void Connect()
        {
            if (IsReady() == false) return;

            if (uint.TryParse(_code, out uint code) == false || code > 999999)
            {
                Log("연결 코드 6자리를 입력하세요.");
                return;
            }

            string[] hosts = _hosts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < hosts.Length; i++)
            {
                hosts[i] = hosts[i].Trim();
            }

            bool started = _context.Connect(hosts, _controlPort, code);
            Log(started
                ? $"연결 시작 ({string.Join(", ", hosts)} : {_controlPort})"
                : "연결 시작 실패 (이미 연결 중이거나 주소 없음)");
        }

        [ContextMenu("끊기")]
        private void Disconnect()
        {
            if (IsReady() == false) return;
            _context.Disconnect();
        }

        /// <summary>Rejected면 사유까지 찍음 (RejectReason은 StopReason보다 먼저 갱신됨)</summary>
        private void LogStopReason(FaceLinkClientStopReason reason)
        {
            if (reason == FaceLinkClientStopReason.Rejected)
            {
                Log($"멈춘 이유: Rejected ({_context.RejectReason})");
                return;
            }
            Log($"멈춘 이유: {reason}");
        }

        /// <summary>
        /// 주입은 Play 중에만 일어나므로, 에디터 상태에서 메뉴를 누른 경우를 막는다
        /// </summary>
        private bool IsReady()
        {
            if (_context != null) return true;

            Debug.LogWarning("[FaceLinkClient] Play 중에만 사용할 수 있어요.");
            return false;
        }

        private void Log(string message)
        {
            Debug.Log($"[FaceLinkClient] {message}");
        }
    }
}