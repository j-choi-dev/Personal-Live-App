using LiveApp.UI;
using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UniRx;
using UnityEngine;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;

namespace LiveAppUI.View
{
    public class ResourceInspectorView : MonoBehaviour
    {
        [SerializeField] private ObservableButton _cancleButton = null;
        [SerializeField] private ObservableButton _closeButton = null;
        [SerializeField] private ListView _listView = null;

        public IObservable<Unit> OnClickClose => _closeButton.OnClick;

        public IObservable<Unit> OnClickCancle => _cancleButton.OnClick;
    }
}
