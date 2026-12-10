using System;
using UniRx;
using UnityEngine;

namespace LiveAppUI.Presenter
{
    /// <summary>
    /// Pairing client측 UI view
    /// </summary>
    public interface IPairingClientView
    {
        /// <summary> 연결 시작 btn </summary>
        IObservable<Unit> OnClickConnect { get; }
        /// <summary> 연결 해제(시도 취소 포함) btn </summary>
        IObservable<Unit> OnClickDisconnect { get; }
        /// <summary> QR스캔 btn </summary>
        IObservable<Unit> OnClickQRScan { get; }
        /// <summary> ClientView UI 닫기 btn </summary>
        IObservable<Unit> OnClickClose { get; }
        /// <summary>QR 스캔 취소 btn</summary>
        IObservable<Unit> OnClickCancelScan { get; }

        /// <summary> pc주소 입력칸의 현재 값</summary>
        string AddressInputText { get; }
        /// <summary> 연결 코드 입력칸의 현재 값</summary>
        string CodeInputText { get; }

        /// <summary>PairingClientView On </summary>
        void Show();
        /// <summary>PairingClientView Off </summary>
        void Hide();
        /// <summary> pc 주소 inputfield 세팅 </summary>
        void SetAddressInputText(string text);
        /// <summary> 연결된 pc 주소 label 세팅 </summary>
        /// <summary> code inputfield 세팅 </summary>
        void SetCodeInputText(string text);
        void SetMessageText(string text);
        /// <summary> connection state, 버튼 interactable 세팅</summary>
        void SetState(LiveAppUI.Model.PairingClientStatus status);
        /// <summary> 화면 꺼짐 방지 on,off </summary>
        void SetScreenAwake(bool flag);
        /// <summary> QR 스캔 화면 on </summary>
        void ShowScanner(Texture cameraTex);
        /// <summary> QR 스캔 화면 off </summary>
        void HideScanner();
        /// <summary> 스캔 영상 바르게 세우고 화면을 가득채우도록 맞춤 </summary>
        void SetScannerOrientation(int rotationAngle, bool isUpsideDown);
    }
}
