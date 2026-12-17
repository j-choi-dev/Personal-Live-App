using Cysharp.Threading.Tasks;
using LiveAppUI.Domain;
using LiveAppUI.Model;
using UniRx;
using UnityEngine;
using Zenject;

namespace LiveAppUI.Presenter
{
    /// <summary>
    /// ITransformInspectorView infra <-> TransformInspectorModel presenter
    /// </summary>
    public class TransformInspectorPresenter : MonoBehaviour
    {
        ITransformInspectorView _view;
        ITransformInspectorModel _model;

        [Inject]
        public void Initialize(
            ITransformInspectorView view,
            ITransformInspectorModel model)
        {
            _view = view;
            _model = model;
        }

        public void Awake()
        {
            SubscribeView();
            SubscribeModel();
        }

        private void SubscribeView()
        {
            _view.OnValueChanged
                .Subscribe(data => _model.SetValue(data.property, data.axis, data.value))
                .AddTo(this);

            _view.OnScaleLockChanged
                .Subscribe(isLocked => _model.SetScaleLock(isLocked))
                .AddTo(this);
        }

        private void SubscribeModel()
        {
            _model.OnTargetChanged
                .Subscribe(Render)
                .AddTo(this);

            _model.OnValueChanged
                .Subscribe(data => _view.UpdateValue(data.prop, data.axis, data.value))
                .AddTo (this);
        }

        private void Render(TransformInspectorUIData data)
        {
            _view.ShowEmpty();

            foreach (TransformInspectorChannelData channel in data._channels)
            {
                _view.ShowChannel(channel.Property, channel.Axis, channel.Range, channel.Value);
            }

            _view.SetScaleLockWithoutNotify(_model.IsScaleLocked);
        }
    }
}
