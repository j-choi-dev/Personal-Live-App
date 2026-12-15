using Amazon.S3.Model;
using LiveApp.UI;
using LiveApp.UI.Presenter;
using LiveAppCore;
using LiveAppUI.Domain;
using LiveAppUI.Presenter;
using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

namespace LiveAppUI.View
{
    public class ResourceInspectorView : MonoBehaviour, ITransformInspectorView, IResourceRemoveView

    {
        [SerializeField] private ObservableButton _cancleButton = null;
        [SerializeField] private ObservableButton _closeButton = null;
        [SerializeField] private ObservableDropdown _server = null;
        [SerializeField] private ObservableDropdown _filter = null;
        [SerializeField] private ObservableDropdown _showMode = null;
        [SerializeField] private ListViewWithOneList _listView = null;
        [SerializeField] private ObservableButton _removeButton = null;

        private List<(string id, string name)> _currentItemList = new List<(string id, string name)>();

        public IObservable<Unit> OnClickClose => _closeButton.OnClick;

        public IObservable<Unit> OnClickCancle => _cancleButton.OnClick;

        public IObservable<int> OnServerChange => _server.OnValueChanged;

        public IObservable<int> OnFilterChanged => _filter.OnValueChanged;

        public IObservable<int> OnShowModeChanged => _showMode.OnValueChanged;

        public IObservable<Unit> OnClickRemove => _removeButton.OnClick;

        public int CurrentServerIndex => _server.Value;
        public int CurrentFilterIndex => _filter.Value;
        public int CurrentShowModeIndex => _showMode.Value;

        public IReadOnlyList<string> CurrSelectedItemList => _listView.CurrentSelectedItemList;

        public IObservable<string> OnSelectedItemChanged => _listView.OnSelectedId;

        public bool IsActive => gameObject.activeSelf;

        private Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)> _onValueChanged
            = new Subject<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)>();
        public IObservable<(InspectorTransformProperty property, InspectorTransformAxis axis, float value)> OnValueChanged => _onValueChanged;

        private void Awake()
        {
            _closeButton.OnClick
                .Subscribe(_ => gameObject.SetActive(false))
                .AddTo(this);
        }

        private void Start()
        {
            gameObject.SetActive(true);
        }

        public void AddListItem(string id, string name)
            => _listView.AddItem(id, name);

        public void ClearList()
            => _listView.Clear();

        public void RemoveListItem(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            var item = _currentItemList.FirstOrDefault(arg => arg.id == id);
            _currentItemList.Remove(item);
            _listView.RemoveItem(id);
        }

        public void SetActive(bool isActive)
            => gameObject.SetActive(isActive);

        public void SetFilterList(IReadOnlyList<string> filters)
            => _filter.SetOptions(filters);
        public void SetFilterItem(int index)
            => _filter.SetValueWithoutNotify(index);

        public void SetResourceItemList(IReadOnlyList<(string id, string name)> list)
        {
            _listView.Clear();
            for (var i = 0; i < list.Count; i++)
            {
                _listView.AddItem(list[i].id, list[i].name);
            }
        }

        public void SetServerItem(int index)
            => _server.SetValueWithoutNotify(index);

        public void SetServerList(IReadOnlyList<string> servers)
            => _server.SetOptions(servers);

        public void SetShowModeWithoutNotify(string id, int serverIndex)
        {
            throw new NotImplementedException();
        }

        public void SetTitle(string title)
        {
            return;
        }

        public void UpdateValue(InspectorTransformProperty property, InspectorTransformAxis axis, float value)
        {
            throw new NotImplementedException();
        }

        public void ShowChannel(InspectorTransformProperty property, InspectorTransformAxis axis, ValueRange range, float value)
        {
            throw new NotImplementedException();
        }

        public void ShowEmpty()
        {
            throw new NotImplementedException();
        }
    }
}
