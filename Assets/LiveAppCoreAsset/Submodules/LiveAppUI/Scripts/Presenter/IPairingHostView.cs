using System;
using UniRx;
using UnityEngine;
using System.Collections.Generic;
using System.Text;

namespace LiveAppUI.Presenter
{
    public enum PairingStateSIgnType
    {
        Off     = 0, //꺼짐 (회색)    
        Waiting = 1, //기다리는 중 (노랑)
        Active  = 2, //연결되어 수신 중 (초록)
    }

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
        void SetConnectionState(PairingStateSIgnType type, string text);
        void SetDeviceName(string text);

        void SetButtonStates(bool canStart, bool canStop, bool canDisconnect, bool canRegenerate);

    }
}
