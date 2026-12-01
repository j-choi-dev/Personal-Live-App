using LiveAppUI.Model;
using System;
using UniRx;
using UnityEngine;

namespace LiveAppUI.Presenter
{
   
    public interface IPairingHostView
    {
        /// <summary> Hosting start btn </summary>
        IObservable<Unit> OnClickStart { get; }
        /// <summary> Hosting stop btn </summary>
        IObservable<Unit> OnClickStop { get; }
        /// <summary> 연결된 기기 해제 btn </summary>
        IObservable<Unit> OnClickDisconnect { get; }
        /// <summary> code 재생성 btn </summary>
        IObservable<Unit> OnClickRegenerate { get; }
        /// <summary> HostViewUI 닫기 btn </summary>
        IObservable<Unit> OnClickClose { get; }

        /// <summary> HostViewUI On </summary>
        void Show();
        /// <summary> HostViewUI Off </summary>
        void Hide();
        /// <summary> HostViewUI QR이미지 세팅 </summary>
        void SetQRImage(Texture qrtex);
        /// <summary> QR인증 완료 등 유효하지 않을 때 QR블러처리 </summary>
        void SetQRCover(bool flag);
        /// <summary> HostViewUI address라벨 세팅</summary>
        void SetAddressText(string text);
        /// <summary> HostViewUI code라벨 세팅 </summary>
        void SetCode(string text);
        /// <summary> HostViewUI connection state 세팅 </summary>
        void SetState(PairingHostStatus status);
        /// <summary> HostViewUI devicename 라벨 세팅 </summary>
        void SetDeviceName(string text);

    }
}
