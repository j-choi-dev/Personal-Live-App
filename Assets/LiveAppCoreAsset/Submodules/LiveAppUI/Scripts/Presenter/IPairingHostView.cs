using LiveAppUI.Model;
using System;
using UniRx;
using UnityEngine;

namespace LiveAppUI.Presenter
{
   
    public interface IPairingHostView
    {
        IObservable<Unit> OnClickStart { get; }
        IObservable<Unit> OnClickStop { get; }
        IObservable<Unit> OnClickDisconnect { get; }
        IObservable<Unit> OnClickRegenerate { get; }
        IObservable<Unit> OnClickClose { get; }

        void Show();
        void Hide();
        void SetQRImage(Texture qrtex);

        void SetQRBlur(bool flag);

        void SetAddressText(string text);
        void SetCode(string text);
        void SetState(PairingHostStatus status);
        void SetDeviceName(string text);

    }
}
